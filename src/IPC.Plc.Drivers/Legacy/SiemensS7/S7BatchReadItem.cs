#nullable disable warnings
using System;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Communication.SiemensS7
{
    internal sealed class S7BatchReadItem
    {
        public int Index { get; private set; }
        public PlcBatchReadRequest Request { get; private set; }
        public S7Address Address { get; private set; }
        public int StartByte { get; private set; }
        public int EndByte { get; private set; }
        public int ByteCount { get; private set; }
        public int BitOffset { get; private set; }
        public int ValueCount { get; private set; }
        public string GroupKey { get; private set; }

        public static S7BatchReadItem Create(int index, PlcBatchReadRequest request, S7BatchReadContext context)
        {
            if (request.ElementCount <= 0)
                throw new ArgumentOutOfRangeException("ElementCount");

            S7Address address = context.BuildAddress(request.Address, request.DataType, request.ElementOffset);
            int byteCount = S7DataCodec.GetReadByteCount(request.DataType, address.BitOffset, request.ElementCount, context.Options);
            return new S7BatchReadItem
            {
                Index = index,
                Request = request,
                Address = address,
                StartByte = address.ByteOffset,
                EndByte = address.ByteOffset + byteCount - 1,
                ByteCount = byteCount,
                BitOffset = address.BitOffset,
                ValueCount = request.ElementCount,
                GroupKey = address.Area.ToString("X2") + "|" + address.DbNumber.ToString()
            };
        }

        public static S7BatchReadItem Create(int index, PlcBatchReadRequest request, S7AsyncBatchReadContext context)
        {
            if (request.ElementCount <= 0)
                throw new ArgumentOutOfRangeException("ElementCount");

            S7Address address = context.BuildAddress(request.Address, request.DataType, request.ElementOffset);
            int byteCount = S7DataCodec.GetReadByteCount(request.DataType, address.BitOffset, request.ElementCount, context.Options);
            return new S7BatchReadItem
            {
                Index = index,
                Request = request,
                Address = address,
                StartByte = address.ByteOffset,
                EndByte = address.ByteOffset + byteCount - 1,
                ByteCount = byteCount,
                BitOffset = address.BitOffset,
                ValueCount = request.ElementCount,
                GroupKey = address.Area.ToString("X2") + "|" + address.DbNumber.ToString()
            };
        }
    }
}
