namespace IPC.Plc.Communication.Core;

/// <summary>标识此驱动的临时诊断会话共用的本地硬件。 Identifies the local hardware shared by temporary diagnostic sessions of this driver.</summary>
public interface IPlcLocalDiagnosticResource
{
    /// <summary>直接从配置取得稳定且不含机密的资源标识，无需打开硬件。 Returns a stable, non-secret resource identifier without opening the hardware.</summary>
    /// <param name="options">与目标设备对应的连接配置。 Connection settings for the target device.</param>
    string GetLocalDiagnosticResourceId(PlcConnectionOptions options);
}
