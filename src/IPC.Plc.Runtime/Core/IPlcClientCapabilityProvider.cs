namespace IPC.Plc.Communication.Core
{
    /// <summary>允许客户端声明其支持的读写方式与限制。 Allows a client to describe its I/O capabilities and limits.</summary>
    public interface IPlcClientCapabilityProvider
    {
        /// <summary>获取此客户端的能力声明，包括批读、订阅与并发限制。 Gets the client's declared capabilities, including batch, subscription and concurrency limits.</summary>
        PlcClientCapabilities GetCapabilities();
        // Opt in only when the frames recorded by this client contain no authentication material.
        /// <summary>是否允许诊断捕获报文，默认关闭。仅当报文不含认证信息时启用。 Enables diagnostic frame capture. Leave disabled by default and opt in only for frames free of credentials.</summary>
        bool AllowsDiagnosticFrameCapture => false;
    }
}
