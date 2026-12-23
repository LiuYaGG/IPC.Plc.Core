#nullable disable warnings
using System;

namespace IPC.Plc.Communication.Mqtt
{
    /// <summary>由精确主题和可选选择器组成的 MQTT 标签地址。 Identifies an MQTT tag by exact topic and optional selector.</summary>
    public sealed class MqttTagAddress
    {
        private MqttTagAddress(string topic, string selector)
        {
            Topic = topic;
            Selector = selector;
        }

        /// <summary>获取不含通配符的 MQTT 主题。 Gets the exact MQTT topic without wildcards.</summary>
        public string Topic { get; }
        /// <summary>获取 JSON 字段或 Sparkplug 指标选择器，未指定时为空字符串。 Gets the JSON field or Sparkplug metric selector, or an empty string if omitted.</summary>
        public string Selector { get; }
        /// <summary>返回主题与可选选择器组成的缓存键。 Returns the cache key formed from the topic and optional selector.</summary>
        public string CacheKey => string.IsNullOrEmpty(Selector) ? Topic : Topic + "|" + Selector;

        /// <summary>解析精确主题及竖线后的可选选择器，拒绝通配符。 Parses an exact topic with an optional selector after a vertical bar. Wildcards are rejected.</summary>
        /// <param name="address">不含通配符的主题和可选选择器。 Exact topic with an optional selector.</param>
        public static MqttTagAddress Parse(string address)
        {
            string normalized = (address ?? string.Empty).Trim();
            int separator = normalized.IndexOf('|');
            string topic = (separator < 0 ? normalized : normalized.Substring(0, separator)).Trim();
            string selector = separator < 0 ? string.Empty : normalized.Substring(separator + 1).Trim();
            if (topic.Length == 0 || topic.IndexOfAny(new[] { '#', '+' }) >= 0)
                throw new FormatException("MQTT 标签地址必须使用精确主题，不能包含 # 或 +。");
            if (separator >= 0 && selector.Length == 0)
                throw new FormatException("MQTT 地址的选择器不能为空。");
            return new MqttTagAddress(topic, selector);
        }
    }
}
