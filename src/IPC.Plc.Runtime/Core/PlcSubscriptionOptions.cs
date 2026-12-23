namespace IPC.Plc.Communication.Core
{
    /// <summary>配置订阅发布、采样和通知排队策略。 Configures publishing, sampling and notification queues for a subscription.</summary>
    public sealed class PlcSubscriptionOptions
    {
        /// <summary>默认每秒发布和采样一次，队列长度为 1，满时丢弃最旧通知。 Defaults to one-second publishing and sampling, with a queue of one that discards the oldest notification.</summary>
        public PlcSubscriptionOptions()
        {
            PublishingIntervalMs = 1000;
            SamplingIntervalMs = 1000;
            QueueSize = 1;
            DiscardOldest = true;
        }

        /// <summary>请求的通知发布间隔，单位为毫秒，默认 1000。 Requested publishing interval in milliseconds, default 1000.</summary>
        public int PublishingIntervalMs { get; set; }
        /// <summary>监视项的默认采样间隔，单位为毫秒，默认 1000。 Default sampling interval for monitored items in milliseconds, default 1000.</summary>
        public int SamplingIntervalMs { get; set; }
        /// <summary>每个监视项的通知队列容量，默认 1 条。 Notification queue capacity per monitored item, default 1.</summary>
        public int QueueSize { get; set; }
        /// <summary>队列满时是否丢弃最旧通知，默认开启。 Discards the oldest notification when the queue fills, enabled by default.</summary>
        public bool DiscardOldest { get; set; }
    }
}
