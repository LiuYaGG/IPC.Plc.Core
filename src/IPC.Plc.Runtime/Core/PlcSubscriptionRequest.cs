namespace IPC.Plc.Communication.Core
{
    /// <summary>定义一个监视项的标识、地址、读取范围及采样间隔。 Defines the key, address, read range and sampling interval of a monitored item.</summary>
    public sealed class PlcSubscriptionRequest
    {
        /// <summary>按订阅的默认采样间隔创建监视项请求。 Creates a monitored item using the subscription's default sampling interval.</summary>
        /// <param name="key">通知标识，留空时使用标签地址。 Notification key, defaulting to the address if blank.</param>
        /// <param name="address">标签地址或符号名。 Tag address or symbol name.</param>
        /// <param name="dataType">标签的逻辑数据类型。 Logical tag data type.</param>
        /// <param name="elementCount">元素数量，字符串使用配置容量。 Element count or configured capacity for a string.</param>
        /// <param name="elementOffset">从标签地址起算的零基元素偏移。 Zero-based element offset from the tag address.</param>
        public PlcSubscriptionRequest(string key, string address, PlcDataType dataType, int elementCount, int elementOffset)
            : this(key, address, dataType, elementCount, elementOffset, 0)
        {
        }

        /// <summary>创建可单独指定采样间隔的监视项请求。 Creates a monitored item with a per-item sampling interval.</summary>
        /// <param name="key">通知标识，留空时使用标签地址。 Notification key, defaulting to the address if blank.</param>
        /// <param name="address">标签地址或符号名。 Tag address or symbol name.</param>
        /// <param name="dataType">标签的逻辑数据类型。 Logical tag data type.</param>
        /// <param name="elementCount">元素数量，字符串使用配置容量。 Element count or configured capacity for a string.</param>
        /// <param name="elementOffset">从标签地址起算的零基元素偏移。 Zero-based element offset from the tag address.</param>
        /// <param name="samplingIntervalMs">采样间隔，单位为毫秒，零表示使用订阅默认值。 Sampling interval in milliseconds, or zero for the subscription default.</param>
        public PlcSubscriptionRequest(string key, string address, PlcDataType dataType, int elementCount, int elementOffset, int samplingIntervalMs)
        {
            Key = string.IsNullOrWhiteSpace(key) ? address ?? string.Empty : key;
            Address = address ?? string.Empty;
            DataType = dataType;
            ElementCount = elementCount;
            ElementOffset = elementOffset;
            SamplingIntervalMs = samplingIntervalMs;
        }

        /// <summary>用于关联更新通知的键，未指定时使用标签地址。 Key used to correlate updates, defaulting to the tag address.</summary>
        public string Key { get; private set; }
        /// <summary>设备或服务器中的标签地址。 Tag address on the device or server.</summary>
        public string Address { get; private set; }
        /// <summary>订阅值的解码类型。 Type used to decode subscribed values.</summary>
        public PlcDataType DataType { get; private set; }
        /// <summary>监视的元素数量或字符串配置容量。 Monitored element count or configured string capacity.</summary>
        public int ElementCount { get; private set; }
        /// <summary>从目标地址起算的零基元素偏移。 Zero-based element offset from the target address.</summary>
        public int ElementOffset { get; private set; }
        /// <summary>指定采样间隔，单位为毫秒，零表示沿用订阅默认值。 Sampling interval in milliseconds, with zero selecting the subscription default.</summary>
        public int SamplingIntervalMs { get; private set; }

        /// <summary>保留地址、类型和元素范围，转换为批读请求。 Converts to a batch read request with the same address, type and element range.</summary>
        /// <returns>与当前监视项读取范围相同的请求。 Request covering the same range as the monitored item.</returns>
        public PlcBatchReadRequest ToBatchReadRequest()
        {
            return new PlcBatchReadRequest(Address, DataType, ElementCount, ElementOffset);
        }
    }
}
