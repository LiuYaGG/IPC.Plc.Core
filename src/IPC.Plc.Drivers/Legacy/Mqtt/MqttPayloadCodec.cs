#nullable disable warnings
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Communication.Mqtt
{
    /// <summary>将 MQTT 文本、JSON 或 Sparkplug B 指标转换为标签值。 Converts MQTT text, JSON or Sparkplug B metrics into tag values.</summary>
    public static class MqttPayloadCodec
    {
        /// <summary>从文本或 JSON 消息中提取标量或指定范围的数组元素。 Extracts a scalar or a range of array elements from text or JSON.</summary>
        /// <param name="payload">消息的文本内容。 Message text.</param>
        /// <param name="selector">JSON 字段选择器。纯文本模式下应为空。 JSON field selector. Leave empty for plain text.</param>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        /// <param name="jsonMode">是否按 JSON 解析消息，关闭时使用纯文本。 Whether to parse JSON. If false, the payload is plain text.</param>
        /// <returns>转换为指定标签类型的值。 Value converted to the requested tag type.</returns>
        public static object DecodeText(string payload, string selector, PlcDataType dataType, int elementCount, int elementOffset, bool jsonMode)
        {
            if (!jsonMode)
            {
                if (!string.IsNullOrEmpty(selector))
                    throw new FormatException("Text 模式的 MQTT 标签地址不能包含选择器。");
                if (PlcDataTypeHelper.IsArray(dataType))
                    return ConvertArray(ParseArrayText(payload), dataType, elementCount, elementOffset);
                return ConvertScalar(payload ?? string.Empty, dataType);
            }

            using JsonDocument document = JsonDocument.Parse(payload ?? string.Empty);
            JsonElement value = Select(document.RootElement, selector);
            if (PlcDataTypeHelper.IsArray(dataType))
                return ConvertArray(value, dataType, elementCount, elementOffset);
            return ConvertJsonScalar(value, dataType);
        }

        private static JsonElement ParseArrayText(string text)
        {
            text = (text ?? string.Empty).Trim();
            return text.StartsWith("[", StringComparison.Ordinal)
                ? JsonSerializer.Deserialize<JsonElement>(text)
                : JsonSerializer.SerializeToElement(text.Split(',').Select(part => part.Trim()).ToArray());
        }

        internal static object ParseWriteValue(string text, PlcDataType dataType)
        {
            if (!PlcDataTypeHelper.IsArray(dataType))
                return ConvertScalar(text ?? string.Empty, dataType);
            JsonElement items = ParseArrayText(text);
            return ConvertArray(items, dataType, items.GetArrayLength(), 0);
        }

        /// <summary>将非空 Sparkplug 指标值转换为指定标签类型。 Converts a non-null Sparkplug metric to the specified tag type.</summary>
        /// <param name="value">已解码的 Sparkplug B 指标值。 Decoded Sparkplug B metric value.</param>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <returns>指定类型的标量或数组。 Scalar or array of the requested type.</returns>
        public static object ConvertMetricValue(object value, PlcDataType dataType)
            => ConvertMetricValue(value, dataType, value is Array array ? array.Length : 1, 0);

        internal static object ConvertMetricValue(object value, PlcDataType dataType, int count, int offset)
        {
            if (value == null)
                throw new MqttTagException("Sparkplug B 指标值为空。");
            if (PlcDataTypeHelper.IsArray(dataType))
            {
                if (value is not Array source || source.Rank != 1 || offset < 0 || count <= 0 || (long)offset + count > source.Length)
                    throw new MqttTagException("Sparkplug B 指标不是数组或长度不足。");
                var result = PlcDataTypeHelper.CreateArray(dataType, count);
                var scalar = ToScalarType(dataType);
                for (int i = 0; i < count; i++)
                    result.SetValue(ConvertMetricValue(source.GetValue(offset + i), scalar), i);
                return result;
            }
            if (dataType == PlcDataType.String)
                return Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
            if (dataType == PlcDataType.Bool)
                return value is bool boolean ? boolean : ParseBoolean(Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty);
            if (value is string text) return ConvertScalar(text, dataType);
            return Convert.ChangeType(value, GetScalarType(dataType), CultureInfo.InvariantCulture);
        }

        private static JsonElement Select(JsonElement root, string selector)
        {
            if (string.IsNullOrWhiteSpace(selector) || selector == "$")
                return root;
            string normalized = selector.StartsWith("$.", StringComparison.Ordinal) ? selector.Substring(2) : selector;
            JsonElement current = root;
            foreach (string segment in normalized.Split('.', StringSplitOptions.RemoveEmptyEntries))
            {
                if (current.ValueKind != JsonValueKind.Object || !current.TryGetProperty(segment, out current))
                    throw new MqttTagException("JSON payload 中不存在字段 " + selector + "。");
            }
            return current;
        }

        private static object ConvertJsonScalar(JsonElement value, PlcDataType dataType)
        {
            if (dataType == PlcDataType.String)
                return value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : value.GetRawText();
            if (dataType == PlcDataType.Bool)
                return value.ValueKind == JsonValueKind.True || value.ValueKind != JsonValueKind.False && ParseBoolean(value.ToString());
            return ConvertScalar(value.ToString(), dataType);
        }

        private static object ConvertArray(JsonElement value, PlcDataType dataType, int elementCount, int elementOffset)
        {
            if (value.ValueKind != JsonValueKind.Array)
                throw new MqttTagException("JSON 字段不是数组。");
            int available = value.GetArrayLength() - elementOffset;
            if (elementOffset < 0 || available < elementCount || elementCount <= 0)
                throw new MqttTagException("JSON 数组长度不足以满足元素偏移和数量。");
            Array result = PlcDataTypeHelper.CreateArray(dataType, elementCount);
            int sourceIndex = 0;
            int targetIndex = 0;
            foreach (JsonElement item in value.EnumerateArray())
            {
                if (sourceIndex++ < elementOffset)
                    continue;
                if (targetIndex >= elementCount)
                    break;
                PlcDataType scalar = ToScalarType(dataType);
                result.SetValue(ConvertJsonScalar(item, scalar), targetIndex++);
            }
            return result;
        }

        private static object ConvertScalar(string text, PlcDataType dataType)
        {
            if (dataType == PlcDataType.String) return text;
            if (dataType == PlcDataType.Bool) return ParseBoolean(text);
            if (dataType == PlcDataType.Float)
            {
                float number = float.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
                if (float.IsInfinity(number) || float.IsNaN(number)) throw new FormatException("MQTT 浮点值无效。");
                return number;
            }
            if (dataType == PlcDataType.Double)
            {
                double number = double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
                if (double.IsInfinity(number) || double.IsNaN(number)) throw new FormatException("MQTT 浮点值无效。");
                return number;
            }
            return Convert.ChangeType(text, GetScalarType(dataType), CultureInfo.InvariantCulture);
        }

        private static bool ParseBoolean(string text)
        {
            if (bool.TryParse(text, out bool value)) return value;
            if (text == "1") return true;
            if (text == "0") return false;
            throw new FormatException("布尔值应为 true、false、1 或 0。");
        }

        private static Type GetScalarType(PlcDataType dataType)
        {
            return dataType switch
            {
                PlcDataType.Int8 => typeof(sbyte), PlcDataType.Byte or PlcDataType.UInt8 => typeof(byte),
                PlcDataType.Int16 => typeof(short), PlcDataType.UInt16 => typeof(ushort),
                PlcDataType.Int32 => typeof(int), PlcDataType.UInt32 => typeof(uint),
                PlcDataType.Int64 => typeof(long), PlcDataType.UInt64 => typeof(ulong),
                PlcDataType.Float => typeof(float), PlcDataType.Double => typeof(double),
                _ => throw new NotSupportedException("MQTT 不支持数据类型 " + dataType + "。")
            };
        }

        private static PlcDataType ToScalarType(PlcDataType dataType)
        {
            return dataType switch
            {
                PlcDataType.BoolArray => PlcDataType.Bool,
                PlcDataType.Int8Array => PlcDataType.Int8,
                PlcDataType.ByteArray => PlcDataType.Byte,
                PlcDataType.UInt8Array => PlcDataType.UInt8,
                PlcDataType.Int16Array => PlcDataType.Int16,
                PlcDataType.UInt16Array => PlcDataType.UInt16,
                PlcDataType.Int32Array => PlcDataType.Int32,
                PlcDataType.UInt32Array => PlcDataType.UInt32,
                PlcDataType.Int64Array => PlcDataType.Int64,
                PlcDataType.UInt64Array => PlcDataType.UInt64,
                PlcDataType.FloatArray => PlcDataType.Float,
                PlcDataType.DoubleArray => PlcDataType.Double,
                _ => throw new NotSupportedException("MQTT 不支持数据类型 " + dataType + "。")
            };
        }
    }

    internal sealed class MqttTagException : Exception
    {
        public MqttTagException(string message) : base(message) { }
    }
}
