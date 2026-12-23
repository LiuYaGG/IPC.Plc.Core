using System;
using System.IO;
using System.Net.Sockets;
using NModbus;

namespace IPC.Plc.Communication.Core
{
    /// <summary>携带协议错误代码和受影响的最小范围。驱动应优先使用此异常提供明确分类。 Carries the protocol error code and smallest affected scope. Drivers should prefer this exception over message-based classification.</summary>
    public class PlcProtocolException : Exception
    {
        /// <summary>保存协议故障范围和错误码，未指定范围时按标签错误处理。 Stores the scope and error code, treating an unspecified scope as a tag failure.</summary>
        /// <param name="failureScope">故障影响的最小范围。 Smallest scope affected by the failure.</param>
        /// <param name="message">失败或延后的原因。 Reason for failure or deferral.</param>
        /// <param name="errorCode">可选的协议错误代码。 Optional protocol error code.</param>
        /// <param name="innerException">导致此错误的底层异常。 Underlying exception that caused the error.</param>
        public PlcProtocolException(
            PlcReadFailureScope failureScope,
            string message,
            string? errorCode = null,
            Exception? innerException = null)
            : base(message, innerException)
        {
            FailureScope = failureScope == PlcReadFailureScope.None
                ? PlcReadFailureScope.Tag
                : failureScope;
            ErrorCode = errorCode ?? string.Empty;
        }

        /// <summary>本次协议故障影响的最小范围。 Smallest scope affected by this protocol error.</summary>
        public PlcReadFailureScope FailureScope { get; }

        /// <summary>驱动返回的错误代码，未提供时为空。 Driver error code, empty if omitted.</summary>
        public string ErrorCode { get; }
    }

    /// <summary>根据异常类型和内部异常确定读取故障的影响范围。 Determines read failure scope from exception types and inner exceptions.</summary>
    public static class PlcFailureClassifier
    {
        /// <summary>沿内部异常链查找已知故障类型，无法识别时采用指定范围。 Walks the exception chain for recognized failures and uses the fallback scope if none match.</summary>
        /// <param name="exception">要分析的异常及其内部异常。 Exception and inner exceptions to classify.</param>
        /// <param name="fallback">未识别异常时使用的范围，None 按标签故障处理。 Scope used for unrecognized exceptions, treating None as a tag failure.</param>
        public static PlcReadFailureScope Classify(Exception? exception, PlcReadFailureScope fallback)
        {
            for (Exception? current = exception; current != null; current = current.InnerException)
            {
                if (current is PlcProtocolException protocolException)
                    return protocolException.FailureScope;

                if (current is SlaveException slaveException)
                {
                    int code = Convert.ToInt32(slaveException.SlaveExceptionCode);
                    return code == 1 || code == 2 || code == 3
                        ? PlcReadFailureScope.Tag
                        : code == 10 || code == 11
                            ? PlcReadFailureScope.Transport
                            : PlcReadFailureScope.Device;
                }

                if (current is PlcTagException)
                    return PlcReadFailureScope.Tag;

                if (current is PlcCommunicationException ||
                    current is OperationCanceledException ||
                    current is TimeoutException ||
                    current is IOException ||
                    current is SocketException ||
                    current is ObjectDisposedException)
                    return PlcReadFailureScope.Transport;
            }

            return fallback == PlcReadFailureScope.None ? PlcReadFailureScope.Tag : fallback;
        }

        /// <summary>检查异常是否表明设备、会话或传输层出现故障。 Checks whether an exception indicates a device, session or transport failure.</summary>
        /// <param name="exception">要分析的异常及其内部异常。 Exception and inner exceptions to classify.</param>
        public static bool IsConnectionFailure(Exception? exception)
        {
            return PlcBatchReadResult.IsConnectionFailureScope(
                Classify(exception, PlcReadFailureScope.Tag));
        }
    }
}
