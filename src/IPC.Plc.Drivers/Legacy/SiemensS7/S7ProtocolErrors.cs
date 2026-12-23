#nullable disable warnings
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Communication.SiemensS7
{
    /// <summary>将 S7 应答头和单项返回码转换为协议异常或说明。 Converts S7 acknowledgment and item status codes into exceptions or descriptions.</summary>
    public static class S7ProtocolErrors
    {
        /// <summary>根据 S7 应答头的错误类别和代码创建协议异常。 Creates a protocol exception from the S7 acknowledgment error class and code.</summary>
        /// <param name="errorClass">S7 应答头中的错误类别。 Error class from the S7 acknowledgment header.</param>
        /// <param name="errorCode">S7 应答头中的错误码。 Error code from the S7 acknowledgment header.</param>
        public static PlcProtocolException Ack(byte errorClass, byte errorCode)
        {
            PlcReadFailureScope scope;
            switch (errorClass)
            {
                case 0x81: // application relationship / connection state
                case 0x85: // supplies / job sequencing
                    scope = PlcReadFailureScope.Session;
                    break;
                case 0x82: // object definition
                case 0x87: // access error
                    scope = PlcReadFailureScope.Tag;
                    break;
                default:
                    scope = PlcReadFailureScope.Device;
                    break;
            }

            return new PlcProtocolException(
                scope,
                $"S7 response error: class 0x{errorClass:X2}, code 0x{errorCode:X2}.",
                $"S7-{errorClass:X2}{errorCode:X2}");
        }

        /// <summary>根据单项返回码和操作名称创建 S7 协议异常。 Creates an S7 protocol exception for a failed item and operation.</summary>
        /// <param name="returnCode">应答中单个数据项的返回码。 Status code of an individual response item.</param>
        /// <param name="operation">发生错误的操作名称。 Name of the failed operation.</param>
        public static PlcProtocolException Item(byte returnCode, string operation)
        {
            PlcReadFailureScope scope = returnCode == 0x01
                ? PlcReadFailureScope.Device
                : PlcReadFailureScope.Tag;
            return new PlcProtocolException(
                scope,
                $"S7 {operation} failed: {Describe(returnCode)}",
                $"S7-ITEM-{returnCode:X2}");
        }

        /// <summary>返回 S7 单项返回码的错误说明，未知代码显示为十六进制。 Describes an S7 item error, using hexadecimal for unknown codes.</summary>
        /// <param name="returnCode">应答中单个数据项的返回码。 Status code of an individual response item.</param>
        public static string Describe(byte returnCode)
        {
            switch (returnCode)
            {
                case 0x01: return "hardware fault (0x01).";
                case 0x03: return "object access is not permitted (0x03).";
                case 0x05: return "address is outside the permitted range (0x05).";
                case 0x06: return "data type is not supported (0x06).";
                case 0x07: return "data type is inconsistent (0x07).";
                case 0x0A: return "object does not exist (0x0A).";
                default: return $"return code 0x{returnCode:X2}.";
            }
        }
    }
}
