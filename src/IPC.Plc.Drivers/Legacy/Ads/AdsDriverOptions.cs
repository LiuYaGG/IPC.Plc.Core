#nullable disable warnings
using System;
using System.Net;
using System.Text.Json;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Communication.Ads
{
    internal sealed class AdsDriverOptions
    {
        public string AmsNetId { get; private set; } = string.Empty;
        public bool Direct { get; private set; }
        public string LocalAmsNetId { get; private set; } = string.Empty;
        public int AdsPort { get; private set; } = 851;
        public int StringLength { get; private set; } = 80;
        public int MaxBatchItems { get; private set; } = 100;

        public static AdsDriverOptions Parse(PlcConnectionOptions connection)
        {
            AdsDriverOptions options = new AdsDriverOptions();
            if (!string.IsNullOrWhiteSpace(connection.DriverOptionsJson))
            {
                using JsonDocument document = JsonDocument.Parse(connection.DriverOptionsJson);
                JsonElement root = document.RootElement;
                if (root.ValueKind != JsonValueKind.Object) throw new FormatException("ADS 驱动配置需要 JSON 对象。");
                foreach (var setting in root.EnumerateObject())
                {
                    var value = setting.Value;
                    switch (setting.Name.ToLowerInvariant())
                    {
                        case "adstransport":
                            options.Direct = value.GetString()?.Trim().ToUpperInvariant() switch
                            {
                                "DIRECT" => true,
                                "ROUTER" or "" or null => false,
                                _ => throw new FormatException("adsTransport 只支持 Router 或 Direct。")
                            };
                            break;
                        case "amsnetid": options.AmsNetId = value.GetString()?.Trim() ?? string.Empty; break;
                        case "localamsnetid": options.LocalAmsNetId = value.GetString()?.Trim() ?? string.Empty; break;
                        case "adsport": options.AdsPort = Number(setting, 851, 65535); break;
                        case "adsstringlength": options.StringLength = Number(setting, 80, 4096); break;
                        case "adsmaxbatchitems": options.MaxBatchItems = Number(setting, 100, 500); break;
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(options.AmsNetId) &&
                IPAddress.TryParse(connection.Host, out IPAddress address) &&
                address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
            {
                options.AmsNetId = connection.Host.Trim() + ".1.1";
            }

            return options;
        }

        private static int Number(JsonProperty setting, int fallback, int max)
        {
            string value = setting.Value.ToString().Trim();
            if (value.Length == 0) return fallback;
            if (!int.TryParse(value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int result) ||
                result < 1 || result > max)
                throw new FormatException($"{setting.Name} 应为 1 到 {max} 之间的整数。");
            return result;
        }
    }
}
