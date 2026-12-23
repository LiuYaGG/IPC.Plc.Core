using System.Text.Json.Nodes;
using IPC.Plc.Communication.Core;

namespace IPC.Runtime.Configuration;

/// <summary>转换 WinForm 和 Avalonia 的 project.pb 编号及连接选项，保留原对象。 Maps identifiers and connection options from a WinForm or Avalonia project.pb without modifying the source.</summary>
public static class DesktopProjectMapping
{
    // Frozen desktop wire IDs. Do not use the SDK's enum ordinal for a persisted field.
    /// <summary>将旧工程的数据类型编号映射为 SDK 类型，拒绝未知编号。 Maps a legacy type ID to an SDK data type and rejects unknown IDs.</summary>
    /// <param name="id">原工程存储的数据类型编号。 Data type identifier stored in the original project.</param>
    public static PlcDataType DataType(int id) => id switch
    {
        0 => PlcDataType.Bool, 1 => PlcDataType.Int16, 2 => PlcDataType.UInt16,
        3 => PlcDataType.Int32, 4 => PlcDataType.UInt32, 5 => PlcDataType.Int64,
        6 => PlcDataType.UInt64, 7 => PlcDataType.String, 8 => PlcDataType.Float, 9 => PlcDataType.Double,
        10 => PlcDataType.BoolArray, 11 => PlcDataType.Int16Array, 12 => PlcDataType.UInt16Array,
        13 => PlcDataType.Int32Array, 14 => PlcDataType.UInt32Array, 15 => PlcDataType.Int64Array,
        16 => PlcDataType.UInt64Array, 17 => PlcDataType.FloatArray, 18 => PlcDataType.DoubleArray,
        19 => PlcDataType.Coil, 20 => PlcDataType.CoilArray, 21 => PlcDataType.DiscreteInput,
        22 => PlcDataType.DiscreteInputArray, 23 => PlcDataType.Byte, 24 => PlcDataType.ByteArray,
        25 => PlcDataType.Date, 26 => PlcDataType.TimeOfDay, 27 => PlcDataType.DateTime,
        28 => PlcDataType.LongTime, 29 => PlcDataType.Time,
        _ => throw new ArgumentOutOfRangeException(nameof(id), id, "未知的桌面标签类型。")
    };

    /// <summary>按原工程协议编号复制并转换连接参数，三菱帧编码 0 为二进制，1 为 ASCII。 Copies and converts connection options by legacy protocol ID. MC encoding 0 selects binary and 1 selects ASCII.</summary>
    /// <param name="protocolId">原工程的协议编号。 Protocol ID in the original project.</param>
    /// <param name="source">要复制的源配置。 Source configuration to copy.</param>
    /// <param name="mcFrameEncoding">三菱 MC 编码，0 为二进制，1 为 ASCII。 MC encoding, 0 for binary or 1 for ASCII.</param>
    /// <param name="desktopCertificateStore">桌面应用的 OPC UA 证书存储位置。 OPC UA certificate store location for the desktop application.</param>
    public static PlcConnectionOptions Connection(int protocolId, PlcConnectionOptions source,
        int mcFrameEncoding = 0, string? desktopCertificateStore = null)
    {
        if (source == null) throw new ArgumentNullException(nameof(source));
        var target = source.Copy();
        target.Protocol = protocolId switch
        {
            0 => PlcProtocol.RockwellCip,
            1 => PlcProtocol.SiemensS7,
            2 or 14 => PlcProtocol.MitsubishiMc,
            3 => PlcProtocol.MitsubishiMc1E,
            4 => PlcProtocol.MitsubishiSerial,
            5 => PlcProtocol.MitsubishiQlSerial,
            6 => PlcProtocol.OmronFins,
            7 or 16 or 20 or 23 or 27 or 31 => PlcProtocol.ModbusTcp,
            8 or 17 or 21 or 24 or 26 or 32 => PlcProtocol.ModbusRtu,
            9 => PlcProtocol.OpcUa,
            10 => PlcProtocol.OpcDa,
            11 => PlcProtocol.VirtualPlc,
            12 or 19 or 25 => PlcProtocol.Plugin,
            13 or 28 => PlcProtocol.ModbusUdp,
            15 or 22 or 29 or 30 or 33 or 34 => PlcProtocol.ModbusAscii,
            18 => PlcProtocol.BeckhoffAds,
            _ => throw new ArgumentOutOfRangeException(nameof(protocolId), protocolId, "未知的桌面通信协议。")
        };
        target.DriverId = protocolId switch
        {
            19 => "native.keyence-kv",
            25 => "native.fatek-facon",
            12 when string.IsNullOrWhiteSpace(source.DriverId) => throw new ArgumentException("插件通道缺少驱动 Id。"),
            12 => source.DriverId,
            _ => string.Empty
        };
        if (protocolId == 12) return target;

        var settings = string.IsNullOrWhiteSpace(source.DriverOptionsJson)
            ? new JsonObject()
            : JsonNode.Parse(source.DriverOptionsJson!) as JsonObject ?? throw new FormatException("驱动配置需要 JSON 对象。");
        if (settings.TryGetPropertyValue("StringEncoding", out var encoding))
        {
            settings.Remove("StringEncoding");
            settings["stringEncoding"] = encoding;
        }
        switch (target.Protocol)
        {
            case PlcProtocol.RockwellCip:
                ConfigureRockwell(target, settings);
                break;
            case PlcProtocol.MitsubishiMc:
            case PlcProtocol.MitsubishiMc1E:
                if (target.Protocol == PlcProtocol.MitsubishiMc)
                    settings["mcFrameType"] = protocolId == 14 ? "4E" : "3E";
                settings["mcDataCode"] = mcFrameEncoding switch
                {
                    0 => "Binary", 1 => "ASCII",
                    _ => throw new ArgumentOutOfRangeException(nameof(mcFrameEncoding))
                };
                break;
            case PlcProtocol.ModbusTcp:
            case PlcProtocol.ModbusUdp:
            case PlcProtocol.ModbusRtu:
            case PlcProtocol.ModbusAscii:
                if (target.Rack == 0) target.Rack = 1;
                if (target.Protocol is PlcProtocol.ModbusTcp or PlcProtocol.ModbusUdp)
                {
                    target.Transport = target.Protocol == PlcProtocol.ModbusUdp ? NetworkTransport.Udp : NetworkTransport.Tcp;
                    if (target.Rack is > 247 and <= 255) settings["modbusUnitId"] = target.Rack;
                }
                settings["modbusDataFormat"] = Format(target.WordOrder);
                break;
            case PlcProtocol.OmronFins:
                settings["finsDataFormat"] = Format(target.WordOrder);
                break;
            case PlcProtocol.Plugin:
                if (protocolId == 25 && target.Rack == 0) target.Rack = 1;
                settings["registerDataFormat"] = Format(target.WordOrder);
                break;
            case PlcProtocol.BeckhoffAds:
                settings["adsTransport"] = "Direct";
                break;
            case PlcProtocol.OpcUa:
                // The desktop UI stored SignAndEncrypt even when its policy was explicitly None.
                if (string.Equals(target.OpcUaSecurityPolicy, "None", StringComparison.OrdinalIgnoreCase))
                    target.OpcUaMessageSecurityMode = "None";
                target.OpcUaScalarStrings = true;
                if (desktopCertificateStore != null) target.OpcUaDesktopCertificateStore = desktopCertificateStore;
                break;
        }
        target.DriverOptionsJson = settings.ToJsonString();
        return target;
    }

    private static string Format(PlcWordOrder order) => order switch
    {
        PlcWordOrder.ABCD => "ABCD", PlcWordOrder.CDAB => "CDAB",
        PlcWordOrder.BADC => "BADC", PlcWordOrder.DCBA => "DCBA",
        _ => throw new ArgumentOutOfRangeException(nameof(order))
    };

    private static void ConfigureRockwell(PlcConnectionOptions target, JsonObject options)
    {
        string model = options["PlcType"]?.ToString().Trim().ToUpperInvariant() ?? "";
        options["controllerProfile"] = model switch
        {
            "" or "CONTROLLOGIX" or "COMPACTLOGIX" => "Logix",
            "MICRO800" => "Micro800",
            "PLC5" => "PLC-5",
            "SLC500" or "MICROLOGIX" => "SLC/MicroLogix",
            _ => throw new ArgumentException("未知的 AB 控制器型号 " + model)
        };
        if (model is "PLC5" or "SLC500" or "MICROLOGIX")
            target.Protocol = PlcProtocol.RockwellPccc;
        else
            options["cipByteType"] = "SINT";
        string path = options["Path"]?.ToString().Trim() ?? "";
        if (path.Length == 0) return;
        if (path.IndexOf('/') < 0 && path.IndexOf(';') < 0)
        {
            string[] parts = path.Split(',');
            if (parts.Length % 2 != 0 || parts.Any(string.IsNullOrWhiteSpace))
                throw new FormatException("AB 路由应包含成对的端口与链路地址。");
            path = string.Join("/", Enumerable.Range(0, parts.Length / 2)
                .Select(i => parts[2 * i].Trim() + "," + parts[2 * i + 1].Trim()));
        }
        options["cipRouteMode"] = "Custom";
        options["cipRoutePath"] = path;
    }
}
