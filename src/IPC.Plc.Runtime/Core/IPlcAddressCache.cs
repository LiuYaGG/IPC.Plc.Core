namespace IPC.Plc.Communication.Core;

/// <summary>释放运行中设备配置已移除的符号所占用的远程资源。 Releases remote resources for symbols removed from a live device configuration.</summary>
public interface IPlcAddressCache
{
    /// <summary>根据当前配置保留仍在使用的地址并清理过期句柄。 Retains addresses in the current configuration and releases stale handles.</summary>
    /// <param name="configured">设备仍在使用的全部地址及读取范围。 All addresses and read ranges still used by the device.</param>
    /// <param name="cancellationToken">用于请求取消本次操作的令牌。 Token for requesting cancellation of this operation.</param>
    ValueTask RetainConfiguredAddressesAsync(IEnumerable<PlcBatchReadRequest> configured, CancellationToken cancellationToken);
}
