using System.Threading;
using System.Threading.Tasks;

namespace IPC.Plc.Communication.Core;

/// <summary>按标签配置的有效容量写入字符串，容量不含协议头。 Writes a string using the configured tag capacity, excluding protocol headers.</summary>
public interface IPlcStringWriter
{
    /// <summary>在给定偏移处按标签容量异步写入字符串。 Writes a string asynchronously at the given offset using the tag's configured capacity.</summary>
    /// <param name="address">标签地址或符号名。 Tag address or symbol name.</param>
    /// <param name="value">要写入的字符串。 String to write.</param>
    /// <param name="capacity">不含协议头的标签容量，寄存器字符串按字节计算，OPC UA 按字符串长度计算。 Tag capacity excluding headers. Register strings count bytes and OPC UA uses string length.</param>
    /// <param name="elementOffset">从标签地址起算的零基元素偏移。 Zero-based element offset from the tag address.</param>
    /// <param name="cancellationToken">用于请求取消本次操作的令牌。 Token for requesting cancellation of this operation.</param>
    ValueTask WriteStringAsync(string address, string value, int capacity, int elementOffset, CancellationToken cancellationToken);
}
