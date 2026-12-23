#nullable disable warnings
/*----------------------------------------------------------------
* 项目名称 ：IPC.Plc.Drivers.Legacy
* 项目描述 ：
* 类 名 称 ：RockwellCipProtocolDriver
* 类 描 述 ：
* 所在的域 ：
* 命名空间 ：IPC.Plc.Drivers.Legacy
* 机器名称 ：UNKNOWN 
* CLR 版本 ：10.0.0
* 作    者 ：ipc
* 创建时间 ：2026-06-23 17:52:06
* 更新时间 ：2026-06-23 17:52:06
* 版 本 号 ：v1.0.0.0
*******************************************************************
* Copyright @ ipc 2026. All rights reserved.
*******************************************************************
//----------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using IPC.Plc.Communication.Ads;
using IPC.Plc.Communication.Bacnet;
using IPC.Plc.Communication.CanOpen;
using IPC.Plc.Communication.Cip;
using IPC.Plc.Communication.Core;
using IPC.Plc.Communication.Dnp3;
using IPC.Plc.Communication.MitsubishiMc;
using IPC.Plc.Communication.MitsubishiMc1E;
using IPC.Plc.Communication.MitsubishiQlSerial;
using IPC.Plc.Communication.MitsubishiSerial;
using IPC.Plc.Communication.ModbusAscii;
using IPC.Plc.Communication.ModbusRtu;
using IPC.Plc.Communication.Mqtt;
using IPC.Plc.Communication.OmronFins;
using IPC.Plc.Communication.OpcDa;
using IPC.Plc.Communication.OpcUa;
using IPC.Plc.Communication.Pccc;
using IPC.Plc.Communication.SiemensS7;
using IPC.Plc.Communication.Snmp;

namespace IPC.Plc.Drivers.Legacy
{
    /// <summary>DNP3 TCP 协议驱动，提供客户端工厂和标签校验。 Driver for DNP3 TCP with client creation and tag validation.</summary>
    public sealed class Dnp3ProtocolDriver : LegacyProtocolDriver
    {
        /// <summary>初始化 DNP3 TCP 驱动及其协议标识。 Initializes the DNP3 TCP driver and its protocol identifier.</summary>
        public Dnp3ProtocolDriver()
            : base("legacy.dnp3", "DNP3 TCP Master", PlcProtocol.Dnp3)
        {
        }

        /// <summary>根据连接配置构造协议客户端。此工厂名称为兼容旧插件而保留。 Creates a protocol client. The factory name is retained for compatibility with existing plugins.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
        protected override IPlcClient CreateLicensedClient(PlcConnectionOptions options)
        {
            Dnp3Runtime.EnsureAvailable();
            return CreateDnp3Client(options);
        }

        // Keep the adapter reference out of the JIT path until both platform and runtime are checked.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static IPlcClient CreateDnp3Client(PlcConnectionOptions options) => new Dnp3Client(options);

        /// <summary>按协议规则检查标签地址、数据类型和元素范围。 Checks the tag address, data type and element range against protocol rules.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        /// <returns>通过时返回校验后的地址信息，失败时给出原因。 Validated address information on success, or the reason for rejection.</returns>
        public override PlcTagValidationResult ValidateTag(PlcConnectionOptions options, string address, PlcDataType dataType, int elementCount, int elementOffset)
        {
            string normalized = (address ?? string.Empty).Trim();
            try
            {
                Dnp3Address parsed = Dnp3Address.Parse(normalized);
                if (elementCount != 1 || elementOffset != 0)
                    return PlcTagValidationResult.Invalid(normalized, "DNP3 点位不使用元素数量或偏移。");
                _ = Dnp3ValueCodec.ConvertValue(parsed.PointType == Dnp3PointType.Binary ? false : 0, dataType);
                return PlcTagValidationResult.Valid(parsed.ToString());
            }
            catch (Exception ex) when (ex is FormatException || ex is OverflowException || ex is NotSupportedException)
            {
                return PlcTagValidationResult.Invalid(normalized, ex.Message);
            }
        }
    }

    /// <summary>Beckhoff TwinCAT ADS 协议驱动，提供客户端工厂和标签校验。 Driver for Beckhoff TwinCAT ADS with client creation and tag validation.</summary>
    public sealed class BeckhoffAdsProtocolDriver : LegacyProtocolDriver
    {
        /// <summary>初始化 Beckhoff TwinCAT ADS 驱动及其协议标识。 Initializes the Beckhoff TwinCAT ADS driver and its protocol identifier.</summary>
        public BeckhoffAdsProtocolDriver()
            : base("legacy.beckhoff-ads", "Beckhoff TwinCAT ADS", PlcProtocol.BeckhoffAds)
        {
        }

        /// <summary>根据连接配置构造协议客户端。此工厂名称为兼容旧插件而保留。 Creates a protocol client. The factory name is retained for compatibility with existing plugins.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
        protected override IPlcClient CreateLicensedClient(PlcConnectionOptions options)
        {
            return new BeckhoffAdsClient(options);
        }

        /// <summary>按协议规则检查标签地址、数据类型和元素范围。 Checks the tag address, data type and element range against protocol rules.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        /// <returns>通过时返回校验后的地址信息，失败时给出原因。 Validated address information on success, or the reason for rejection.</returns>
        public override PlcTagValidationResult ValidateTag(
            PlcConnectionOptions options,
            string address,
            PlcDataType dataType,
            int elementCount,
            int elementOffset)
        {
            string normalized = (address ?? string.Empty).Trim();
            try
            {
                _ = AdsAddress.Parse(normalized);
                if (elementCount <= 0 || elementOffset < 0)
                    return PlcTagValidationResult.Invalid(normalized, "元素数量或偏移无效。");
                _ = AdsDataCodec.GetManagedType(dataType);
                return PlcTagValidationResult.Valid(normalized);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is FormatException || ex is NotSupportedException)
            {
                return PlcTagValidationResult.Invalid(normalized, ex.Message);
            }
        }
    }

    /// <summary>SNMP v1/v2c/v3 协议驱动，提供客户端工厂和标签校验。 Driver for SNMP v1/v2c/v3 with client creation and tag validation.</summary>
    public sealed class SnmpProtocolDriver : LegacyProtocolDriver
    {
        /// <summary>初始化 SNMP v1/v2c/v3 驱动及其协议标识。 Initializes the SNMP v1/v2c/v3 driver and its protocol identifier.</summary>
        public SnmpProtocolDriver()
            : base("legacy.snmp", "SNMP v1/v2c/v3", PlcProtocol.Snmp)
        {
        }

        /// <summary>根据连接配置构造协议客户端。此工厂名称为兼容旧插件而保留。 Creates a protocol client. The factory name is retained for compatibility with existing plugins.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
        protected override IPlcClient CreateLicensedClient(PlcConnectionOptions options)
        {
            return new SnmpClient(options);
        }

        /// <summary>按协议规则检查标签地址、数据类型和元素范围。 Checks the tag address, data type and element range against protocol rules.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        /// <returns>通过时返回校验后的地址信息，失败时给出原因。 Validated address information on success, or the reason for rejection.</returns>
        public override PlcTagValidationResult ValidateTag(
            PlcConnectionOptions options,
            string address,
            PlcDataType dataType,
            int elementCount,
            int elementOffset)
        {
            string normalized = (address ?? string.Empty).Trim();
            try
            {
                normalized = SnmpAddress.Parse(normalized);
                if (elementCount != 1 || elementOffset != 0)
                    return PlcTagValidationResult.Invalid(normalized, "SNMP OID 不使用元素数量或偏移。");
                if (PlcDataTypeHelper.IsArray(dataType) || dataType == PlcDataType.Coil || dataType == PlcDataType.DiscreteInput)
                    return PlcTagValidationResult.Invalid(normalized, "SNMP 不支持该数据类型。");
                return PlcTagValidationResult.Valid(normalized);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is FormatException || ex is NotSupportedException)
            {
                return PlcTagValidationResult.Invalid(normalized, ex.Message);
            }
        }
    }

    /// <summary>MQTT / Sparkplug B 协议驱动，提供客户端工厂和标签校验。 Driver for MQTT / Sparkplug B with client creation and tag validation.</summary>
    public sealed class MqttSouthboundProtocolDriver : LegacyProtocolDriver
    {
        /// <summary>初始化 MQTT / Sparkplug B 驱动及其协议标识。 Initializes the MQTT / Sparkplug B driver and its protocol identifier.</summary>
        public MqttSouthboundProtocolDriver()
            : base("legacy.mqtt-southbound", "MQTT / Sparkplug B 南向", PlcProtocol.MqttClient)
        {
        }

        /// <summary>根据连接配置构造协议客户端。此工厂名称为兼容旧插件而保留。 Creates a protocol client. The factory name is retained for compatibility with existing plugins.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
        protected override IPlcClient CreateLicensedClient(PlcConnectionOptions options)
        {
            return new MqttSouthboundClient(options);
        }

        /// <summary>按协议规则检查标签地址、数据类型和元素范围。 Checks the tag address, data type and element range against protocol rules.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        /// <returns>通过时返回校验后的地址信息，失败时给出原因。 Validated address information on success, or the reason for rejection.</returns>
        public override PlcTagValidationResult ValidateTag(
            PlcConnectionOptions options,
            string address,
            PlcDataType dataType,
            int elementCount,
            int elementOffset)
        {
            string normalized = (address ?? string.Empty).Trim();
            try
            {
                MqttTagAddress parsed = MqttTagAddress.Parse(normalized);
                if (elementCount <= 0 || elementOffset < 0)
                    return PlcTagValidationResult.Invalid(parsed.CacheKey, "元素数量或偏移无效。");
                if (dataType == PlcDataType.Coil || dataType == PlcDataType.CoilArray ||
                    dataType == PlcDataType.DiscreteInput || dataType == PlcDataType.DiscreteInputArray)
                    return PlcTagValidationResult.Invalid(parsed.CacheKey, "MQTT 请使用 Bool 或 BoolArray，不支持 Modbus 位类型。");
                return PlcTagValidationResult.Valid(parsed.CacheKey);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is FormatException || ex is NotSupportedException)
            {
                return PlcTagValidationResult.Invalid(normalized, ex.Message);
            }
        }
    }

    /// <summary>Rockwell Logix CIP 协议驱动，提供客户端工厂和标签校验。 Driver for Rockwell Logix CIP with client creation and tag validation.</summary>
    public sealed class RockwellCipProtocolDriver : LegacyProtocolDriver
    {
        /// <summary>初始化 Rockwell Logix CIP 驱动及其协议标识。 Initializes the Rockwell Logix CIP driver and its protocol identifier.</summary>
        public RockwellCipProtocolDriver()
            : base("legacy.rockwell-cip", "Rockwell CIP", PlcProtocol.RockwellCip)
        {
        }

        /// <summary>根据连接配置构造协议客户端。此工厂名称为兼容旧插件而保留。 Creates a protocol client. The factory name is retained for compatibility with existing plugins.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
        protected override IPlcClient CreateLicensedClient(PlcConnectionOptions options)
        {
            return new CipClient(options);
        }

        /// <summary>按协议规则检查标签地址、数据类型和元素范围。 Checks the tag address, data type and element range against protocol rules.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        /// <returns>通过时返回校验后的地址信息，失败时给出原因。 Validated address information on success, or the reason for rejection.</returns>
        public override PlcTagValidationResult ValidateTag(
            PlcConnectionOptions options,
            string address,
            PlcDataType dataType,
            int elementCount,
            int elementOffset)
        {
            string normalized = (address ?? string.Empty).Trim();
            if (!CipExplicitAddress.IsExplicit(normalized))
            {
                var validation = base.ValidateTag(options, normalized, dataType, elementCount, elementOffset);
                if (!validation.IsValid) return validation;
                if (CipBatchReadItem.TrySplitTrailingSingleIndex(normalized, out string symbol, out int index))
                    return PlcTagValidationResult.Valid(normalized, symbol, (long)index + elementOffset);
                return PlcTagValidationResult.Valid(normalized, normalized, elementOffset);
            }

            if (PlcTemporal.IsTemporal(dataType))
                return PlcTagValidationResult.Invalid(normalized, "Logix 时间类型仅支持符号标签，不支持 CIP 对象属性。");

            try
            {
                _ = CipExplicitAddress.Parse(normalized);
                if (elementCount <= 0 || elementOffset < 0)
                    return PlcTagValidationResult.Invalid(normalized, "元素数量和偏移无效。");
                if (dataType == PlcDataType.String && elementOffset != 0)
                    return PlcTagValidationResult.Invalid(normalized, "CIP 字符串属性不支持元素偏移。");
                if (dataType == PlcDataType.Coil || dataType == PlcDataType.CoilArray ||
                    dataType == PlcDataType.DiscreteInput || dataType == PlcDataType.DiscreteInputArray)
                    return PlcTagValidationResult.Invalid(normalized, "通用 CIP 对象属性不支持 Modbus 位类型。");
                return PlcTagValidationResult.Valid(normalized);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is FormatException || ex is OverflowException)
            {
                return PlcTagValidationResult.Invalid(normalized, ex.Message);
            }
        }
    }

    /// <summary>EtherNet/IP 协议驱动，提供客户端工厂和标签校验。 Driver for EtherNet/IP with client creation and tag validation.</summary>
    public sealed class EtherNetIpProtocolDriver : LegacyProtocolDriver
    {
        /// <summary>初始化 EtherNet/IP 驱动及其协议标识。 Initializes the EtherNet/IP driver and its protocol identifier.</summary>
        public EtherNetIpProtocolDriver()
            : base("legacy.ethernet-ip", "EtherNet/IP", PlcProtocol.EtherNetIp)
        {
        }

        /// <summary>根据连接配置构造协议客户端。此工厂名称为兼容旧插件而保留。 Creates a protocol client. The factory name is retained for compatibility with existing plugins.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
        protected override IPlcClient CreateLicensedClient(PlcConnectionOptions options)
        {
            return new EtherNetIpClient(options);
        }

        /// <summary>按协议规则检查标签地址、数据类型和元素范围。 Checks the tag address, data type and element range against protocol rules.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        /// <returns>通过时返回校验后的地址信息，失败时给出原因。 Validated address information on success, or the reason for rejection.</returns>
        public override PlcTagValidationResult ValidateTag(
            PlcConnectionOptions options,
            string address,
            PlcDataType dataType,
            int elementCount,
            int elementOffset)
        {
            string normalized = (address ?? string.Empty).Trim();
            try
            {
                if (PlcTemporal.IsTemporal(dataType))
                    return PlcTagValidationResult.Invalid(normalized, "通用 EtherNet/IP 设备不支持 Logix 时间类型。");
                if (EtherNetIpIoAddress.IsIoAddress(normalized))
                {
                    EtherNetIpDriverOptions driverOptions = EtherNetIpDriverOptions.Parse(options.DriverOptionsJson);
                    if (!driverOptions.UsesImplicitIo)
                        return PlcTagValidationResult.Invalid(normalized, "Input/Output 周期地址需要把 I/O 模式设置为 Implicit。");
                    EtherNetIpIoAddress ioAddress = EtherNetIpIoAddress.Parse(normalized);
                    if (elementCount <= 0 || elementOffset < 0)
                        return PlcTagValidationResult.Invalid(normalized, "元素数量和偏移必须有效。");
                    if (ioAddress.BitOffset.HasValue && dataType != PlcDataType.Bool && dataType != PlcDataType.BoolArray)
                        return PlcTagValidationResult.Invalid(normalized, "带位偏移的周期 I/O 地址只支持 Bool 或 BoolArray。");
                    int configuredLength = ioAddress.Direction == EtherNetIpIoDirection.Input
                        ? driverOptions.InputLength
                        : driverOptions.OutputLength;
                    if (configuredLength > 0)
                    {
                        int lastExclusive;
                        if (ioAddress.BitOffset.HasValue)
                        {
                            int bitCount = dataType == PlcDataType.BoolArray ? elementCount : 1;
                            int lastBit = checked(ioAddress.BitOffset.Value + elementOffset + bitCount - 1);
                            lastExclusive = checked(ioAddress.ByteOffset + lastBit / 8 + 1);
                        }
                        else
                        {
                            int scalarSize = dataType == PlcDataType.String ? 1 : Math.Max(1, PlcDataTypeHelper.GetElementSize(dataType));
                            int valueCount = dataType == PlcDataType.String ? elementCount : PlcDataTypeHelper.IsArray(dataType) ? elementCount : 1;
                            lastExclusive = checked(ioAddress.ByteOffset + elementOffset * scalarSize + valueCount * scalarSize);
                        }
                        if (lastExclusive > configuredLength)
                            return PlcTagValidationResult.Invalid(normalized, "周期 I/O 标签超出已配置的 Assembly 数据长度。");
                    }
                    return PlcTagValidationResult.Valid(normalized);
                }

                normalized = EtherNetIpAddress.Normalize(normalized);
                _ = CipExplicitAddress.Parse(normalized);
                if (elementCount <= 0 || elementOffset < 0)
                    return PlcTagValidationResult.Invalid(normalized, "元素数量和偏移必须有效。");
                if (dataType == PlcDataType.String && elementOffset != 0)
                    return PlcTagValidationResult.Invalid(normalized, "CIP 字符串属性不支持元素偏移。");
                if (dataType == PlcDataType.Coil || dataType == PlcDataType.CoilArray ||
                    dataType == PlcDataType.DiscreteInput || dataType == PlcDataType.DiscreteInputArray)
                    return PlcTagValidationResult.Invalid(normalized, "EtherNet/IP 对象属性请使用 Bool/BoolArray，不支持 Modbus 位类型。");
                return PlcTagValidationResult.Valid(normalized);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is FormatException || ex is OverflowException)
            {
                return PlcTagValidationResult.Invalid(normalized, ex.Message);
            }
        }
    }

    /// <summary>Rockwell PCCC 协议驱动，提供客户端工厂和标签校验。 Driver for Rockwell PCCC with client creation and tag validation.</summary>
    public sealed class RockwellPcccProtocolDriver : LegacyProtocolDriver
    {
        /// <summary>初始化 Rockwell PCCC 驱动及其协议标识。 Initializes the Rockwell PCCC driver and its protocol identifier.</summary>
        public RockwellPcccProtocolDriver()
            : base("legacy.rockwell-pccc", "Rockwell PCCC", PlcProtocol.RockwellPccc)
        {
        }

        /// <summary>根据连接配置构造协议客户端。此工厂名称为兼容旧插件而保留。 Creates a protocol client. The factory name is retained for compatibility with existing plugins.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
        protected override IPlcClient CreateLicensedClient(PlcConnectionOptions options)
        {
            return new PcccClient(options);
        }

        /// <summary>按协议规则检查标签地址、数据类型和元素范围。 Checks the tag address, data type and element range against protocol rules.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        /// <returns>通过时返回校验后的地址信息，失败时给出原因。 Validated address information on success, or the reason for rejection.</returns>
        public override PlcTagValidationResult ValidateTag(
            PlcConnectionOptions options,
            string address,
            PlcDataType dataType,
            int elementCount,
            int elementOffset)
        {
            string normalized = (address ?? string.Empty).Trim();
            try
            {
                PcccAddress parsed = PcccAddress.Parse(normalized);
                if (elementCount <= 0 || elementOffset < 0)
                    return PlcTagValidationResult.Invalid(normalized, "元素数量和偏移无效。");
                parsed = parsed.AddElementOffset(elementOffset);
                parsed.EnsureByteRange(PcccDataCodec.GetByteCount(parsed, dataType, elementCount));
                if (parsed.BitNumber.HasValue && dataType != PlcDataType.Bool)
                    return PlcTagValidationResult.Invalid(normalized, "PCCC位地址必须使用Bool数据类型。");
                if (dataType == PlcDataType.String && parsed.FileTypeName != "ST")
                    return PlcTagValidationResult.Invalid(normalized, "PCCC String 必须使用 ST 文件地址。");
                if (parsed.FileTypeName == "ST" && dataType != PlcDataType.String)
                    return PlcTagValidationResult.Invalid(normalized, "PCCC ST文件必须使用String数据类型。");
                if (dataType == PlcDataType.Int64 || dataType == PlcDataType.UInt64 || dataType == PlcDataType.Double ||
                    dataType == PlcDataType.Int64Array || dataType == PlcDataType.UInt64Array || dataType == PlcDataType.DoubleArray ||
                    dataType == PlcDataType.Coil || dataType == PlcDataType.CoilArray ||
                    dataType == PlcDataType.DiscreteInput || dataType == PlcDataType.DiscreteInputArray)
                    return PlcTagValidationResult.Invalid(normalized, "PCCC不支持该数据类型。");
                return PlcTagValidationResult.Valid(normalized, $"{parsed.FileTypeCode}|{parsed.FileNumber}|{parsed.SubElement}",
                    (long)parsed.ElementNumber * 16 + parsed.BitNumber.GetValueOrDefault());
            }
            catch (Exception ex) when (ex is ArgumentException || ex is FormatException || ex is OverflowException)
            {
                return PlcTagValidationResult.Invalid(normalized, ex.Message);
            }
        }
    }

    /// <summary>Siemens S7 协议驱动，提供客户端工厂和标签校验。 Driver for Siemens S7 with client creation and tag validation.</summary>
    public sealed class SiemensS7ProtocolDriver : LegacyProtocolDriver
    {
        /// <summary>初始化 Siemens S7 驱动及其协议标识。 Initializes the Siemens S7 driver and its protocol identifier.</summary>
        public SiemensS7ProtocolDriver()
            : base("legacy.siemens-s7", "Siemens S7", PlcProtocol.SiemensS7)
        {
        }

        /// <summary>根据连接配置构造协议客户端。此工厂名称为兼容旧插件而保留。 Creates a protocol client. The factory name is retained for compatibility with existing plugins.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
        protected override IPlcClient CreateLicensedClient(PlcConnectionOptions options)
        {
            return new S7Client(options);
        }

        /// <summary>按协议规则检查标签地址、数据类型和元素范围。 Checks the tag address, data type and element range against protocol rules.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        /// <returns>通过时返回校验后的地址信息，失败时给出原因。 Validated address information on success, or the reason for rejection.</returns>
        public override PlcTagValidationResult ValidateTag(
            PlcConnectionOptions options,
            string address,
            PlcDataType dataType,
            int elementCount,
            int elementOffset)
        {
            string normalized = (address ?? string.Empty).Trim();
            try
            {
                S7Address start = S7Address.Parse(normalized, dataType, elementOffset);
                if (PlcTemporal.IsTemporal(dataType))
                {
                    var error = TemporalError(options, dataType, elementCount);
                    if (error != null) return PlcTagValidationResult.Invalid(normalized, error);
                    start.AddByteOffset(PlcTemporal.GetS7Size(dataType, options) - 1);
                }
                if (elementCount <= 0 || elementOffset < 0)
                    return PlcTagValidationResult.Invalid(normalized, "元素数量或偏移无效。");
                if (dataType == PlcDataType.String && elementCount > 254)
                    return PlcTagValidationResult.Invalid(normalized, "S7 STRING 长度必须为 1–254 字节，不包含两个长度头字节。");
                if ((dataType == PlcDataType.Coil || dataType == PlcDataType.CoilArray ||
                     dataType == PlcDataType.DiscreteInput || dataType == PlcDataType.DiscreteInputArray))
                    return PlcTagValidationResult.Invalid(normalized, "Siemens S7 请使用 Bool 或 BoolArray，不支持 Modbus 位类型。");
                bool hasBitSuffix = Regex.IsMatch(normalized, @"(?:DBX|[MIQVEA]X?)[0-9]+\.[0-9]+$", RegexOptions.IgnoreCase);
                if (hasBitSuffix && dataType != PlcDataType.Bool && dataType != PlcDataType.BoolArray)
                    return PlcTagValidationResult.Invalid(normalized, "带 .bit 后缀的 S7 地址必须使用 Bool 或 BoolArray。" );
                return PlcTagValidationResult.Valid(normalized, $"{start.Area}|{start.DbNumber}", (long)start.ByteOffset * 8 + start.BitOffset);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is FormatException || ex is OverflowException)
            {
                return PlcTagValidationResult.Invalid(normalized, ex.Message);
            }
        }
    }

    /// <summary>Mitsubishi MC 3E/4E 协议驱动，提供客户端工厂和标签校验。 Driver for Mitsubishi MC 3E/4E with client creation and tag validation.</summary>
    public sealed class MitsubishiMcProtocolDriver : LegacyProtocolDriver
    {
        /// <summary>初始化 Mitsubishi MC 3E/4E 驱动及其协议标识。 Initializes the Mitsubishi MC 3E/4E driver and its protocol identifier.</summary>
        public MitsubishiMcProtocolDriver()
            : base("legacy.mitsubishi-mc", "Mitsubishi MC", PlcProtocol.MitsubishiMc)
        {
        }

        /// <summary>根据连接配置构造协议客户端。此工厂名称为兼容旧插件而保留。 Creates a protocol client. The factory name is retained for compatibility with existing plugins.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
        protected override IPlcClient CreateLicensedClient(PlcConnectionOptions options)
        {
            return new McClient(options);
        }

        /// <summary>按协议规则检查标签地址、数据类型和元素范围。 Checks the tag address, data type and element range against protocol rules.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        /// <returns>通过时返回校验后的地址信息，失败时给出原因。 Validated address information on success, or the reason for rejection.</returns>
        public override PlcTagValidationResult ValidateTag(PlcConnectionOptions options, string address, PlcDataType dataType, int elementCount, int elementOffset)
        {
            string normalized = (address ?? string.Empty).Trim();
            try
            {
                var start = McAddress.Parse(normalized, string.Equals(McDriverOptions.Parse(options).DataCode, "ASCII", StringComparison.OrdinalIgnoreCase)).ResolveOffset(dataType, elementOffset);
                return start.ValidateRange(normalized, dataType, elementCount, elementOffset);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is FormatException || ex is OverflowException)
            {
                return PlcTagValidationResult.Invalid(normalized, ex.Message);
            }
        }
    }

    /// <summary>Mitsubishi MC 1E 协议驱动，提供客户端工厂和标签校验。 Driver for Mitsubishi MC 1E with client creation and tag validation.</summary>
    public sealed class MitsubishiMc1EProtocolDriver : LegacyProtocolDriver
    {
        /// <summary>初始化 Mitsubishi MC 1E 驱动及其协议标识。 Initializes the Mitsubishi MC 1E driver and its protocol identifier.</summary>
        public MitsubishiMc1EProtocolDriver()
            : base("legacy.mitsubishi-mc-1e", "Mitsubishi MC 1E", PlcProtocol.MitsubishiMc1E)
        {
        }

        /// <summary>根据连接配置构造协议客户端。此工厂名称为兼容旧插件而保留。 Creates a protocol client. The factory name is retained for compatibility with existing plugins.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
        protected override IPlcClient CreateLicensedClient(PlcConnectionOptions options)
        {
            return new Mc1EClient(options);
        }

        /// <summary>按协议规则检查标签地址、数据类型和元素范围。 Checks the tag address, data type and element range against protocol rules.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        /// <returns>通过时返回校验后的地址信息，失败时给出原因。 Validated address information on success, or the reason for rejection.</returns>
        public override PlcTagValidationResult ValidateTag(PlcConnectionOptions options, string address, PlcDataType dataType, int elementCount, int elementOffset)
        {
            string normalized = (address ?? string.Empty).Trim();
            try
            {
                var start = Mc1EAddress.Parse(normalized, McDriverOptions.Parse(options).Hexadecimal1EXY).ResolveOffset(dataType, elementOffset);
                return start.ValidateRange(normalized, dataType, elementCount, elementOffset);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is FormatException || ex is OverflowException)
            {
                return PlcTagValidationResult.Invalid(normalized, ex.Message);
            }
        }
    }

    /// <summary>Mitsubishi FX Serial 协议驱动，提供客户端工厂和标签校验。 Driver for Mitsubishi FX Serial with client creation and tag validation.</summary>
    public sealed class MitsubishiSerialProtocolDriver : LegacyProtocolDriver
    {
        /// <summary>初始化 Mitsubishi FX Serial 驱动及其协议标识。 Initializes the Mitsubishi FX Serial driver and its protocol identifier.</summary>
        public MitsubishiSerialProtocolDriver()
            : base("legacy.mitsubishi-serial", "Mitsubishi FX Serial", PlcProtocol.MitsubishiSerial)
        {
        }

        /// <summary>根据连接配置构造协议客户端。此工厂名称为兼容旧插件而保留。 Creates a protocol client. The factory name is retained for compatibility with existing plugins.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
        protected override IPlcClient CreateLicensedClient(PlcConnectionOptions options)
        {
            return new MitsubishiSerialClient(options);
        }

        /// <summary>按协议规则检查标签地址、数据类型和元素范围。 Checks the tag address, data type and element range against protocol rules.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        /// <returns>通过时返回校验后的地址信息，失败时给出原因。 Validated address information on success, or the reason for rejection.</returns>
        public override PlcTagValidationResult ValidateTag(PlcConnectionOptions options, string address, PlcDataType dataType, int elementCount, int elementOffset)
        {
            string normalized = (address ?? string.Empty).Trim();
            try
            {
                var start = MitsubishiSerialAddress.Parse(normalized).ResolveOffset(dataType, elementOffset);
                return start.ValidateRange(normalized, dataType, elementCount, elementOffset);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is FormatException || ex is OverflowException)
            {
                return PlcTagValidationResult.Invalid(normalized, ex.Message);
            }
        }
    }

    /// <summary>Mitsubishi Q/L Serial 协议驱动，提供客户端工厂和标签校验。 Driver for Mitsubishi Q/L Serial with client creation and tag validation.</summary>
    public sealed class MitsubishiQlSerialProtocolDriver : LegacyProtocolDriver
    {
        /// <summary>初始化 Mitsubishi Q/L Serial 驱动及其协议标识。 Initializes the Mitsubishi Q/L Serial driver and its protocol identifier.</summary>
        public MitsubishiQlSerialProtocolDriver()
            : base("legacy.mitsubishi-ql-serial", "Mitsubishi Q/L Serial", PlcProtocol.MitsubishiQlSerial)
        {
        }

        /// <summary>根据连接配置构造协议客户端。此工厂名称为兼容旧插件而保留。 Creates a protocol client. The factory name is retained for compatibility with existing plugins.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
        protected override IPlcClient CreateLicensedClient(PlcConnectionOptions options)
        {
            return new MitsubishiQlSerialClient(options);
        }

        /// <summary>按协议规则检查标签地址、数据类型和元素范围。 Checks the tag address, data type and element range against protocol rules.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        /// <returns>通过时返回校验后的地址信息，失败时给出原因。 Validated address information on success, or the reason for rejection.</returns>
        public override PlcTagValidationResult ValidateTag(PlcConnectionOptions options, string address, PlcDataType dataType, int elementCount, int elementOffset)
        {
            string normalized = (address ?? string.Empty).Trim();
            try
            {
                var start = MitsubishiQlSerialAddress.Parse(normalized).ResolveOffset(dataType, elementOffset);
                return start.ValidateRange(normalized, dataType, elementCount, elementOffset);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is FormatException || ex is OverflowException)
            {
                return PlcTagValidationResult.Invalid(normalized, ex.Message);
            }
        }
    }

    /// <summary>Omron FINS 协议驱动，提供客户端工厂和标签校验。 Driver for Omron FINS with client creation and tag validation.</summary>
    public sealed class OmronFinsProtocolDriver : LegacyProtocolDriver
    {
        /// <summary>初始化 Omron FINS 驱动及其协议标识。 Initializes the Omron FINS driver and its protocol identifier.</summary>
        public OmronFinsProtocolDriver()
            : base("legacy.omron-fins", "Omron FINS", PlcProtocol.OmronFins)
        {
        }

        /// <summary>根据连接配置构造协议客户端。此工厂名称为兼容旧插件而保留。 Creates a protocol client. The factory name is retained for compatibility with existing plugins.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
        protected override IPlcClient CreateLicensedClient(PlcConnectionOptions options)
        {
            return new FinsClient(options);
        }

        /// <summary>按协议规则检查标签地址、数据类型和元素范围。 Checks the tag address, data type and element range against protocol rules.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        /// <returns>通过时返回校验后的地址信息，失败时给出原因。 Validated address information on success, or the reason for rejection.</returns>
        public override PlcTagValidationResult ValidateTag(
            PlcConnectionOptions options,
            string address,
            PlcDataType dataType,
            int elementCount,
            int elementOffset)
        {
            string normalized = (address ?? string.Empty).Trim();
            try
            {
                if (elementCount <= 0 || elementOffset < 0)
                    return PlcTagValidationResult.Invalid(normalized, "元素数量或偏移无效。");
                FinsDataCodec.EnsureSupportedType(dataType, elementOffset);

                FinsDriverOptions driverOptions = FinsDriverOptions.Parse(options);
                FinsAddress parsed = FinsAddress.Parse(normalized, dataType, driverOptions);
                FinsAddress start;
                if (FinsDataCodec.IsBitType(dataType))
                {
                    int count = PlcDataTypeHelper.IsArray(dataType) ? elementCount : 1;
                    start = parsed.OffsetBits(PlcDataTypeHelper.IsArray(dataType) ? elementOffset : 0);
                    start.EnsureRange(count, true);
                }
                else
                {
                    if (parsed.HasBitIndex)
                        return PlcTagValidationResult.Invalid(normalized, "非 Bool 类型不能使用 FINS 位地址。");
                    int offset = PlcDataTypeHelper.IsArray(dataType)
                        ? FinsDataCodec.GetWordOffset(dataType, elementOffset)
                        : 0;
                    int count = PlcDataTypeHelper.IsArray(dataType) || dataType == PlcDataType.String
                        ? elementCount
                        : 1;
                    start = parsed.OffsetWords(offset);
                    start.EnsureRange(FinsDataCodec.GetWordCount(dataType, count, elementOffset), false);
                }

                return PlcTagValidationResult.Valid(normalized, start.Area.Name, (long)start.WireWordAddress * 16 + Math.Max(0, start.BitIndex));
            }
            catch (Exception ex) when (
                ex is ArgumentException ||
                ex is FormatException ||
                ex is OverflowException ||
                ex is NotSupportedException)
            {
                return PlcTagValidationResult.Invalid(normalized, ex.Message);
            }
        }
    }

    /// <summary>Modbus RTU 协议驱动，提供客户端工厂和标签校验。 Driver for Modbus RTU with client creation and tag validation.</summary>
    public sealed class ModbusRtuProtocolDriver : LegacyProtocolDriver
    {
        /// <summary>初始化 Modbus RTU 驱动及其协议标识。 Initializes the Modbus RTU driver and its protocol identifier.</summary>
        public ModbusRtuProtocolDriver()
            : base("legacy.modbus-rtu", "Modbus RTU", PlcProtocol.ModbusRtu)
        {
        }

        /// <summary>根据连接配置构造协议客户端。此工厂名称为兼容旧插件而保留。 Creates a protocol client. The factory name is retained for compatibility with existing plugins.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
        protected override IPlcClient CreateLicensedClient(PlcConnectionOptions options)
        {
            return new ModbusRtuClient(options);
        }
    }

    /// <summary>Modbus ASCII 协议驱动，提供客户端工厂和标签校验。 Driver for Modbus ASCII with client creation and tag validation.</summary>
    public sealed class ModbusAsciiProtocolDriver : LegacyProtocolDriver
    {
        /// <summary>初始化 Modbus ASCII 驱动及其协议标识。 Initializes the Modbus ASCII driver and its protocol identifier.</summary>
        public ModbusAsciiProtocolDriver()
            : base("legacy.modbus-ascii", "Modbus ASCII", PlcProtocol.ModbusAscii)
        {
        }

        /// <summary>根据连接配置构造协议客户端。此工厂名称为兼容旧插件而保留。 Creates a protocol client. The factory name is retained for compatibility with existing plugins.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
        protected override IPlcClient CreateLicensedClient(PlcConnectionOptions options)
        {
            return new ModbusAsciiClient(options);
        }
    }

    /// <summary>BACnet/IP 协议驱动，提供客户端工厂和标签校验。 Driver for BACnet/IP with client creation and tag validation.</summary>
    public sealed class BacnetIpProtocolDriver : LegacyProtocolDriver
    {
        /// <summary>初始化 BACnet/IP 驱动及其协议标识。 Initializes the BACnet/IP driver and its protocol identifier.</summary>
        public BacnetIpProtocolDriver()
            : base("legacy.bacnet-ip", "BACnet/IP", PlcProtocol.BacnetIp)
        {
        }

        /// <summary>根据连接配置构造协议客户端。此工厂名称为兼容旧插件而保留。 Creates a protocol client. The factory name is retained for compatibility with existing plugins.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
        protected override IPlcClient CreateLicensedClient(PlcConnectionOptions options)
        {
            return new BacnetIpClient(options);
        }
    }

    /// <summary>CANopen 协议驱动，提供客户端工厂和标签校验。 Driver for CANopen with client creation and tag validation.</summary>
    public sealed class CanOpenProtocolDriver : LegacyProtocolDriver
    {
        /// <summary>初始化 CANopen 驱动及其协议标识。 Initializes the CANopen driver and its protocol identifier.</summary>
        public CanOpenProtocolDriver()
            : base("legacy.canopen", "CANopen", PlcProtocol.CanOpen)
        {
        }

        /// <summary>根据连接配置构造协议客户端。此工厂名称为兼容旧插件而保留。 Creates a protocol client. The factory name is retained for compatibility with existing plugins.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
        protected override IPlcClient CreateLicensedClient(PlcConnectionOptions options)
        {
            return new CanOpenClient(options);
        }

        /// <summary>按协议规则检查标签地址、数据类型和元素范围。 Checks the tag address, data type and element range against protocol rules.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        /// <returns>通过时返回校验后的地址信息，失败时给出原因。 Validated address information on success, or the reason for rejection.</returns>
        public override PlcTagValidationResult ValidateTag(
            PlcConnectionOptions options,
            string address,
            PlcDataType dataType,
            int elementCount,
            int elementOffset)
        {
            string normalized = (address ?? string.Empty).Trim();
            try
            {
                CanOpenDriverOptions driverOptions = CanOpenDriverOptions.Parse(options.DriverOptionsJson);
                CanOpenServiceAddress parsed = CanOpenServiceAddress.Parse(normalized, driverOptions.DefaultNodeId);
                if (elementCount <= 0 || elementOffset < 0)
                    return PlcTagValidationResult.Invalid(normalized, "元素数量和偏移必须有效。");
                if (parsed.BitOffset.HasValue && dataType != PlcDataType.Bool && dataType != PlcDataType.BoolArray)
                    return PlcTagValidationResult.Invalid(normalized, "带位偏移的 PDO 地址只支持 Bool 或 BoolArray。");
                if (parsed.BitOffset.HasValue)
                {
                    int bitCount = dataType == PlcDataType.BoolArray ? elementCount : 1;
                    int lastBit = checked(parsed.BitOffset.Value + elementOffset + bitCount - 1);
                    if ((long)parsed.ByteOffset + lastBit / 8 >= 8)
                        return PlcTagValidationResult.Invalid(normalized, "PDO 位标签超出 8 字节标准帧范围。");
                }
                if ((parsed.Kind == CanOpenServiceKind.Heartbeat || parsed.Kind == CanOpenServiceKind.Emergency) &&
                    PlcDataTypeHelper.IsArray(dataType))
                    return PlcTagValidationResult.Invalid(normalized, "Heartbeat 和 EMCY 状态只支持标量标签。");
                if ((parsed.Kind == CanOpenServiceKind.Tpdo || parsed.Kind == CanOpenServiceKind.Rpdo) && !parsed.BitOffset.HasValue)
                {
                    int count = PlcDataTypeHelper.IsArray(dataType) ? elementCount : 1;
                    int byteCount = dataType == PlcDataType.String ? elementCount : checked(CanOpenDataCodec.GetScalarByteCount(dataType) * count);
                    if (parsed.ByteOffset + (long)elementOffset * Math.Max(1, CanOpenDataCodec.GetScalarByteCount(dataType)) + byteCount > 8)
                        return PlcTagValidationResult.Invalid(normalized, "PDO 标签超出 8 字节标准帧范围。");
                }
                return PlcTagValidationResult.Valid(normalized);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is FormatException || ex is OverflowException || ex is NotSupportedException)
            {
                return PlcTagValidationResult.Invalid(normalized, ex.Message);
            }
        }
    }

    /// <summary>OPC UA 协议驱动，提供客户端工厂和标签校验。 Driver for OPC UA with client creation and tag validation.</summary>
    public sealed class OpcUaProtocolDriver : LegacyProtocolDriver
    {
        /// <summary>初始化 OPC UA 驱动及其协议标识。 Initializes the OPC UA driver and its protocol identifier.</summary>
        public OpcUaProtocolDriver()
            : base("legacy.opc-ua", "OPC UA", PlcProtocol.OpcUa)
        {
        }

        /// <summary>按协议规则检查标签地址、数据类型和元素范围。 Checks the tag address, data type and element range against protocol rules.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        /// <returns>通过时返回校验后的地址信息，失败时给出原因。 Validated address information on success, or the reason for rejection.</returns>
        public override PlcTagValidationResult ValidateTag(PlcConnectionOptions options, string address, PlcDataType dataType, int elementCount, int elementOffset)
        {
            var validation = base.ValidateTag(options, address, dataType, elementCount, elementOffset);
            if (!validation.IsValid) return validation;
            try { _ = global::Opc.Ua.ExpandedNodeId.Parse(address.Trim()); }
            catch (Exception ex) when (ex is global::Opc.Ua.ServiceResultException or FormatException or ArgumentException or OverflowException)
            {
                return PlcTagValidationResult.Invalid(address, ex.Message);
            }
            return validation;
        }

        /// <summary>根据连接配置构造协议客户端。此工厂名称为兼容旧插件而保留。 Creates a protocol client. The factory name is retained for compatibility with existing plugins.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
        protected override IPlcClient CreateLicensedClient(PlcConnectionOptions options)
        {
            return new OpcUaClient(options);
        }
    }

    /// <summary>OPC DA 协议驱动，提供客户端工厂和标签校验。 Driver for OPC DA with client creation and tag validation.</summary>
    public sealed class OpcDaProtocolDriver : LegacyProtocolDriver
    {
        /// <summary>初始化 OPC DA 驱动及其协议标识。 Initializes the OPC DA driver and its protocol identifier.</summary>
        public OpcDaProtocolDriver()
            : base("legacy.opc-da", "OPC DA", PlcProtocol.OpcDa)
        {
        }

        /// <summary>根据连接配置构造协议客户端。此工厂名称为兼容旧插件而保留。 Creates a protocol client. The factory name is retained for compatibility with existing plugins.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
        protected override IPlcClient CreateLicensedClient(PlcConnectionOptions options)
        {
            if (!OperatingSystem.IsWindows())
                throw new PlatformNotSupportedException("OPC DA requires Windows COM.");
            return new OpcDaClient(options);
        }
    }

    /// <summary>内置协议驱动基类，提供协议匹配、标签校验和客户端创建接口。 Base driver for matching built-in protocols, validating tags and creating clients.</summary>
    public abstract class LegacyProtocolDriver : IProtocolDriver, IProtocolDriverMetadata, IPlcClientCapabilityProvider, IPlcTagDefinitionValidator
    {
        /// <summary>设置驱动标识、显示名称和协议类型。 Sets the driver identifier, display name and protocol.</summary>
        /// <param name="driverId">用于匹配连接配置的驱动标识。 Driver identifier used to match connection settings.</param>
        /// <param name="displayName">在设备配置中显示的驱动名称。 Driver name shown during device configuration.</param>
        /// <param name="protocol">驱动对应的通信协议。 Communication protocol handled by this driver.</param>
        protected LegacyProtocolDriver(string driverId, string displayName, PlcProtocol protocol)
        {
            DriverId = driverId;
            DisplayName = displayName;
            Protocol = protocol;
        }

        /// <summary>获取连接配置用于选择驱动的标识。 Gets the identifier used to select the driver in connection settings.</summary>
        public string DriverId { get; private set; }

        /// <summary>获取界面中显示的驱动名称。 Gets the driver name displayed in the user interface.</summary>
        public string DisplayName { get; private set; }

        /// <summary>获取通信使用的协议标识。 Gets the protocol identifier used for communication.</summary>
        public PlcProtocol Protocol { get; private set; }

        /// <summary>优先匹配驱动标识，未指定时按协议匹配。 Matches the driver identifier first, falling back to the protocol when no identifier is specified.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <returns>可以处理此连接配置时为 true。 True if the driver handles the connection settings.</returns>
        public virtual bool Supports(PlcConnectionOptions options)
        {
            if (options == null)
                return false;

            if (string.Equals(options.DriverId, DriverId, StringComparison.OrdinalIgnoreCase))
                return true;

            return options.Protocol == Protocol && string.IsNullOrWhiteSpace(options.DriverId);
        }

        /// <summary>按连接配置创建客户端，使用前需建立连接。 Creates a client from the connection settings. Connect it before use.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
        public IPlcClient CreateClient(PlcConnectionOptions options)
        {
            return CreateLicensedClient(options);
        }

        // Retain the protected factory name for compatibility with existing plugins.
        // Client creation no longer performs commercial license validation.
        /// <summary>根据连接配置构造协议客户端。此工厂名称为兼容旧插件而保留。 Creates a protocol client. The factory name is retained for compatibility with existing plugins.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
        protected abstract IPlcClient CreateLicensedClient(PlcConnectionOptions options);

        /// <summary>返回连接参数定义，包括默认值和取值限制。 Returns connection parameter definitions, including defaults and constraints.</summary>
        /// <returns>可用于生成连接配置表单的参数列表。 Parameter list for building a connection settings form.</returns>
        public virtual IList<PlcConnectionParameterDefinition> GetConnectionParameters()
        {
            return PlcConnectionParameterCatalog.ForProtocol(Protocol);
        }

        /// <summary>返回驱动支持的操作、首选采集方式和并发限制。 Returns supported operations, preferred acquisition mode and concurrency constraints.</summary>
        /// <returns>描述驱动读写及采集能力的对象。 Description of the driver's read, write and acquisition capabilities.</returns>
        public virtual PlcClientCapabilities GetCapabilities()
        {
            return PlcClientCapabilityCatalog.ForProtocol(Protocol);
        }

        /// <summary>按协议规则检查标签地址、数据类型和元素范围。 Checks the tag address, data type and element range against protocol rules.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        /// <returns>通过时返回校验后的地址信息，失败时给出原因。 Validated address information on success, or the reason for rejection.</returns>
        public virtual PlcTagValidationResult ValidateTag(
            PlcConnectionOptions options,
            string address,
            PlcDataType dataType,
            int elementCount,
            int elementOffset)
        {
            if (PlcTemporal.IsTemporal(dataType))
            {
                var error = TemporalError(options, dataType, elementCount);
                if (error != null) return PlcTagValidationResult.Invalid(address, error);
            }
            return PlcProtocolTagValidator.Validate(Protocol, address, dataType, elementCount, elementOffset);
        }

        private protected string? TemporalError(PlcConnectionOptions options, PlcDataType type, int count)
        {
            if (count != 1) return "日期和时间类型仅支持单个元素。";
            try { PlcTemporal.EnsureSupported(Protocol, type, options); }
            catch (Exception ex) when (ex is ArgumentException or System.Text.Json.JsonException or InvalidOperationException)
            {
                return ex.Message;
            }
            return null;
        }
    }
}
