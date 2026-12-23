using System;
using System.Threading;

namespace IPC.Plc.Communication.Core;

/// <summary>按请求启用诊断，观察驱动实际发送和接收的帧。 Enables request-scoped observation of frames actually sent or received by a driver.</summary>
public static class PlcDiagnosticTrace
{
    private static readonly AsyncLocal<Action<string, ReadOnlyMemory<byte>>?> Listener = new();

    /// <summary>当前异步上下文的报文监听器，未启用时为空。 Frame listener in the current asynchronous context, or null if disabled.</summary>
    public static Action<string, ReadOnlyMemory<byte>>? Current => Listener.Value;

    /// <summary>记录完整报文。TX 方向同时标记已发送的写入分段。 Records a complete frame. A TX frame also marks an armed write segment as transmitted.</summary>
    /// <param name="direction">报文方向，TX 表示发送，RX 表示接收。 Frame direction, TX for outgoing and RX for incoming frames.</param>
    /// <param name="frame">完整的报文字节。 Bytes of the complete frame.</param>
    public static void Record(string direction, byte[] frame)
    {
        if (direction == "TX") PlcWriteDelivery.Transmitted();
        Current?.Invoke(direction, frame);
    }

    /// <summary>将报文头和正文合并后通知监听器，TX 方向同时记录发送状态。 Combines header and body for the listener and tracks transmission for TX frames.</summary>
    /// <param name="direction">报文方向，TX 表示发送，RX 表示接收。 Frame direction, TX for outgoing and RX for incoming frames.</param>
    /// <param name="header">报文头字节。 Frame header bytes.</param>
    /// <param name="body">报文正文字节。 Frame body bytes.</param>
    public static void Record(string direction, byte[] header, byte[] body)
    {
        if (direction == "TX") PlcWriteDelivery.Transmitted();
        var capture = Current;
        if (capture == null) return;
        if (body.Length == 0) { capture(direction, header); return; }
        byte[] frame = new byte[header.Length + body.Length];
        header.CopyTo(frame, 0);
        body.CopyTo(frame, header.Length);
        capture(direction, frame);
    }

    /// <summary>安装当前请求的监听器，释放返回的作用域可恢复原监听器。 Installs a listener for this request. Disposing the returned scope restores the previous listener.</summary>
    /// <param name="listener">接收方向和原始帧内容的回调。 Callback receiving the direction and the raw frame.</param>
    public static IDisposable Begin(Action<string, ReadOnlyMemory<byte>> listener) => new Scope(listener);

    private sealed class Scope(Action<string, ReadOnlyMemory<byte>> listener) : IDisposable
    {
        private readonly Action<string, ReadOnlyMemory<byte>>? _previous = Install(listener);
        public void Dispose() => Listener.Value = _previous;

        private static Action<string, ReadOnlyMemory<byte>>? Install(Action<string, ReadOnlyMemory<byte>> next)
        {
            var previous = Listener.Value;
            Listener.Value = next;
            return previous;
        }
    }
}
