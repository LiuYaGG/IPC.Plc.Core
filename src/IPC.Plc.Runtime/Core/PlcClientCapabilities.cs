namespace IPC.Plc.Communication.Core
{
    /// <summary>描述驱动可用的访问方式、并发要求和批次限制。 Describes driver access modes, concurrency requirements and batch limits.</summary>
    public sealed class PlcClientCapabilities
    {
        /// <summary>默认启用同步单项读写，并要求串行访问。 Defaults to synchronous single-item reads and writes with serialized access.</summary>
        public PlcClientCapabilities()
        {
            AsyncKind = PlcClientAsyncKind.SyncOnly;
            PreferredReadMode = PlcPreferredReadMode.Single;
            SupportsRead = true;
            SupportsWrite = true;
            RequiresSerializedAccess = true;
            Notes = string.Empty;
        }

        /// <summary>客户端处理异步调用的方式。 How the client handles asynchronous calls.</summary>
        public PlcClientAsyncKind AsyncKind { get; set; }
        /// <summary>首选采集方式，默认为单项读取。 Preferred acquisition mode, defaulting to single reads.</summary>
        public PlcPreferredReadMode PreferredReadMode { get; set; }
        /// <summary>是否支持读取标签。 Indicates support for reading tags.</summary>
        public bool SupportsRead { get; set; }
        /// <summary>是否支持写入标签。 Indicates support for writing tags.</summary>
        public bool SupportsWrite { get; set; }
        /// <summary>是否使用原生异步通信。 Indicates whether the driver uses native asynchronous I/O.</summary>
        public bool SupportsNativeAsync { get; set; }
        /// <summary>是否支持在一个批次中读取多个标签。 Indicates support for reading multiple tags in a batch.</summary>
        public bool SupportsBatchRead { get; set; }
        /// <summary>是否支持订阅数据更新。 Indicates support for subscribing to data updates.</summary>
        public bool SupportsSubscription { get; set; }
        /// <summary>是否可在读取前检查标签地址。 Indicates whether tag addresses can be validated before reading.</summary>
        public bool SupportsAddressValidation { get; set; }
        /// <summary>同一客户端能否同时处理多个请求。 Indicates whether one client can handle concurrent requests.</summary>
        public bool SupportsConcurrentRequests { get; set; }
        /// <summary>是否需要逐个执行请求以避免并发访问。 Indicates whether requests must run one at a time.</summary>
        public bool RequiresSerializedAccess { get; set; }
        /// <summary>单次批读的最大项数，支持批读但未指定正数时规范化为 128。 Maximum items per batch. Normalization uses 128 when batching is supported and no positive limit is set.</summary>
        public int MaxBatchItems { get; set; }
        /// <summary>每个订阅的最大监视项数，支持订阅但未指定正数时规范化为 1000。 Maximum items per subscription. Normalization uses 1000 when subscriptions are supported and no positive limit is set.</summary>
        public int MaxSubscriptionItems { get; set; }
        /// <summary>驱动对使用限制和运行方式的补充说明。 Additional driver notes on usage constraints and operation.</summary>
        public string Notes { get; set; }

        /// <summary>复制全部能力设置，确保修改副本不会影响原对象。 Copies all capabilities so the copy can be edited independently.</summary>
        public PlcClientCapabilities Clone()
        {
            return new PlcClientCapabilities
            {
                AsyncKind = AsyncKind,
                PreferredReadMode = PreferredReadMode,
                SupportsRead = SupportsRead,
                SupportsWrite = SupportsWrite,
                SupportsNativeAsync = SupportsNativeAsync,
                SupportsBatchRead = SupportsBatchRead,
                SupportsSubscription = SupportsSubscription,
                SupportsAddressValidation = SupportsAddressValidation,
                SupportsConcurrentRequests = SupportsConcurrentRequests,
                RequiresSerializedAccess = RequiresSerializedAccess,
                MaxBatchItems = MaxBatchItems,
                MaxSubscriptionItems = MaxSubscriptionItems,
                Notes = Notes ?? string.Empty
            };
        }
    }
}
