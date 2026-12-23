#nullable disable warnings
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Communication.MitsubishiMc
{
    /// <summary>将三菱 MC 帧错误和响应码转换为带故障范围的协议异常。 Maps Mitsubishi MC frame errors and response codes to scoped protocol exceptions.</summary>
    public static class McProtocolErrors
    {
        /// <summary>根据 MC 结束码创建标明标签、批次或设备故障范围的异常。 Maps an MC end code to an exception scoped to a tag, batch or device.</summary>
        /// <param name="code">响应帧中的 MC 结束码。 MC end code in the response frame.</param>
        /// <param name="protocol">错误信息中显示的协议名称。 Protocol name shown in the error message.</param>
        public static PlcProtocolException EndCode(ushort code, string protocol = "MC")
        {
            return new PlcProtocolException(
                Classify(code),
                $"{protocol} request failed with end code 0x{code:X4}.",
                $"{protocol}-{code:X4}");
        }

        /// <summary>根据 1E 状态和可选详细码创建协议异常。 Builds a protocol exception from the 1E status and optional detail code.</summary>
        /// <param name="status">1E 响应状态码。 Status code in the 1E reply.</param>
        /// <param name="detail">可选的详细错误码，0 表示无详细码。 Optional detail code, or zero if absent.</param>
        public static PlcProtocolException Mc1E(byte status, ushort detail = 0)
        {
            PlcReadFailureScope scope = status == 0x5B
                ? PlcReadFailureScope.Tag
                : PlcReadFailureScope.Device;
            string code = detail == 0 ? $"{status:X2}" : $"{status:X2}-{detail:X4}";
            return new PlcProtocolException(
                scope,
                $"MC 1E request failed with response code 0x{code}.",
                "MC1E-" + code);
        }

        /// <summary>为无效 MC 帧创建会话级异常。 Creates a session-level exception for an invalid MC frame.</summary>
        /// <param name="message">错误说明。 Error description.</param>
        public static PlcProtocolException Frame(string message)
        {
            return new PlcProtocolException(
                PlcReadFailureScope.Session,
                message,
                "MC-FRAME");
        }

        private static PlcReadFailureScope Classify(ushort code)
        {
            if ((code >= 0xC051 && code <= 0xC05B) ||
                (code >= 0xC05C && code <= 0xC05F))
                return PlcReadFailureScope.Tag;
            if (code >= 0xC060 && code <= 0xC06F)
                return PlcReadFailureScope.Batch;
            return PlcReadFailureScope.Device;
        }
    }
}
