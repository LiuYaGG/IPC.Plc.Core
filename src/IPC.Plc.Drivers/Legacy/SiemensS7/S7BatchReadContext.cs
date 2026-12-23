#nullable disable warnings
using System;
using System.Threading;
using System.Threading.Tasks;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Communication.SiemensS7
{
    internal sealed class S7BatchReadContext
    {
        public PlcConnectionOptions Options { get; set; }
        public Func<string, PlcDataType, int, S7Address> BuildAddress { get; set; }
        public Func<S7Address, int, byte[]> ReadBytes { get; set; }
        public Func<PlcDataType, string> GetTypeName { get; set; }
        public int MaxReadBytes { get; set; }
    }

    internal sealed class S7AsyncBatchReadContext
    {
        public PlcConnectionOptions Options { get; set; }
        public Func<string, PlcDataType, int, S7Address> BuildAddress { get; set; }
        public Func<S7Address, int, CancellationToken, ValueTask<byte[]>> ReadBytesAsync { get; set; }
        public Func<PlcDataType, string> GetTypeName { get; set; }
        public int MaxReadBytes { get; set; }
    }
}
