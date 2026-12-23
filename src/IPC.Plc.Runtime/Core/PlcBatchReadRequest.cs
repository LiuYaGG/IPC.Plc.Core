namespace IPC.Plc.Communication.Core
{
    /// <summary>描述批读中的单个标签及其元素范围。 Describes one tag and its element range in a batch read.</summary>
    public sealed class PlcBatchReadRequest
    {
        /// <summary>按地址、数据类型、元素数量和偏移创建读取请求。 Creates a read request with an address, data type, element count and offset.</summary>
        /// <param name="address">标签地址或符号名。 Tag address or symbol name.</param>
        /// <param name="dataType">标签的逻辑数据类型。 Logical tag data type.</param>
        /// <param name="elementCount">元素数量，字符串使用配置容量。 Element count or configured capacity for a string.</param>
        /// <param name="elementOffset">从标签地址起算的零基元素偏移。 Zero-based element offset from the tag address.</param>
        public PlcBatchReadRequest(string address, PlcDataType dataType, int elementCount, int elementOffset)
        {
            Address = address ?? string.Empty;
            DataType = dataType;
            ElementCount = elementCount;
            ElementOffset = elementOffset;
        }

        /// <summary>驱动可识别的标签地址或符号名。 Tag address or symbol name understood by the driver.</summary>
        public string Address { get; private set; }
        /// <summary>解码读取数据时使用的标签类型。 Tag type used to decode the response.</summary>
        public PlcDataType DataType { get; private set; }
        /// <summary>请求读取的元素数，字符串使用配置容量。 Number of elements to read, or the configured capacity for a string.</summary>
        public int ElementCount { get; private set; }
        /// <summary>从标签起始地址算起的零基元素偏移。 Zero-based element offset from the tag's base address.</summary>
        public int ElementOffset { get; private set; }
    }
}
