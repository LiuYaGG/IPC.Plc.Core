using System.Threading;
using System.Threading.Tasks;

namespace IPC.Plc.Communication.Core
{
    /// <summary>提供异步连接管理和单标签读写。 Provides asynchronous connection management and single-tag I/O.</summary>
    public interface IAsyncPlcClient
    {
        /// <summary>按客户端已有配置异步建立设备连接。 Opens a device connection asynchronously using the client settings.</summary>
        /// <param name="cancellationToken">用于请求取消本次操作的令牌。 Token for requesting cancellation of this operation.</param>
        ValueTask ConnectAsync(CancellationToken cancellationToken);
        /// <summary>异步断开当前设备连接。 Closes the current device connection asynchronously.</summary>
        /// <param name="cancellationToken">用于请求取消本次操作的令牌。 Token for requesting cancellation of this operation.</param>
        ValueTask DisconnectAsync(CancellationToken cancellationToken);
        /// <summary>异步读取指定地址的标量或元素范围。 Reads a scalar or range of elements asynchronously at the specified address.</summary>
        /// <param name="address">标签地址或符号名。 Tag address or symbol name.</param>
        /// <param name="dataType">标签的逻辑数据类型。 Logical tag data type.</param>
        /// <param name="elementCount">元素数量，字符串使用配置容量。 Element count or configured capacity for a string.</param>
        /// <param name="elementOffset">从标签地址起算的零基元素偏移。 Zero-based element offset from the tag address.</param>
        /// <param name="cancellationToken">用于请求取消本次操作的令牌。 Token for requesting cancellation of this operation.</param>
        /// <returns>解码值及驱动返回的类型和质量信息。 Decoded value with type and quality metadata from the driver.</returns>
        ValueTask<PlcReadResult> ReadAsync(
            string address,
            PlcDataType dataType,
            int elementCount,
            int elementOffset,
            CancellationToken cancellationToken);
        /// <summary>将文本按指定数据类型转换并异步写入目标位置。 Converts text to the requested type and writes it asynchronously at the target position.</summary>
        /// <param name="address">标签地址或符号名。 Tag address or symbol name.</param>
        /// <param name="dataType">标签的逻辑数据类型。 Logical tag data type.</param>
        /// <param name="valueText">驱动按指定类型解析的待写文本。 Text the driver parses as the requested type.</param>
        /// <param name="elementOffset">从标签地址起算的零基元素偏移。 Zero-based element offset from the tag address.</param>
        /// <param name="cancellationToken">用于请求取消本次操作的令牌。 Token for requesting cancellation of this operation.</param>
        ValueTask WriteAsync(
            string address,
            PlcDataType dataType,
            string valueText,
            int elementOffset,
            CancellationToken cancellationToken);
    }
}
