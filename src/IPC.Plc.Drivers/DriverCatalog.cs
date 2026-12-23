using IPC.Plc.Communication.Core;

namespace IPC.Plc.Drivers;

/// <summary>创建驱动描述对象，不建立设备连接。 Creates driver descriptors without opening device connections.</summary>
public static class DriverCatalog
{
    /// <summary>创建本程序集提供的驱动描述对象，不打开设备连接。 Creates the driver descriptors provided by this assembly without connecting to devices.</summary>
    /// <returns>本程序集中的驱动实例列表。 List of driver instances from this assembly.</returns>
    public static IReadOnlyList<IProtocolDriver> CreateAll() =>
    [
        new Legacy.BacnetIpProtocolDriver(),
        new Legacy.BeckhoffAdsProtocolDriver(),
        new Legacy.CanOpenProtocolDriver(),
        new Legacy.Dnp3ProtocolDriver(),
        new Legacy.EtherNetIpProtocolDriver(),
        new Legacy.MitsubishiMc1EProtocolDriver(),
        new Legacy.MitsubishiMcProtocolDriver(),
        new Legacy.MitsubishiQlSerialProtocolDriver(),
        new Legacy.MitsubishiSerialProtocolDriver(),
        new Legacy.ModbusAsciiProtocolDriver(),
        new Legacy.ModbusRtuProtocolDriver(),
        new Legacy.MqttSouthboundProtocolDriver(),
        new Legacy.OmronFinsProtocolDriver(),
        new Legacy.OpcDaProtocolDriver(),
        new Legacy.OpcUaProtocolDriver(),
        new Legacy.RockwellCipProtocolDriver(),
        new Legacy.RockwellPcccProtocolDriver(),
        new Legacy.SiemensS7ProtocolDriver(),
        new Legacy.SnmpProtocolDriver(),

        new Native.Azbil.CplTcpDriver(),
        new Native.Cimon.CimonHmiDriver(),
        new Native.Delta.DeltaRegisterDriver(),
        new Native.Ethercat.EthercatCoeDriver(),
        new Native.Factory.AtlasOpenProtocolDriver(),
        new Native.Factory.MtConnectDriver(),
        new Native.Fatek.FatekDriver(),
        new Native.Focas.FocasDriver(),
        new Native.Fuji.FujiSphDriver(),
        new Native.GeEgd.GeEgdDriver(),
        new Native.GeSrtp.GeSrtpDriver(),
        new Native.Inovance.EasyDriver(),
        new Native.Invt.InvtGoodriveExplicitDriver(),
        new Native.Invt.InvtGoodriveInputDriver(),
        new Native.Keyence.KeyenceKvDriver(),
        new Native.Kuka.C3BridgeDriver(),
        new Native.Kuka.KukaVarProxyDriver(),
        new Native.LsElectric.XgtDriver(),
        new Native.Panasonic.Fp7MewtocolDriver(),
        new Native.Panasonic.MewtocolDatDriver(),
        new Native.Panasonic.PanasonicMewtocolDriver(),
        new Native.Profinet.CifxInputDriver(),
        new Native.Rkc.RkcComMe2Driver(),
        new Native.Robots.AbbIrc5Driver(),
        new Native.Robots.AbbOmniCoreDriver(),
        new Native.Robots.DobotDashboardDriver(),
        new Native.Robots.DobotFeedbackDriver(),
        new Native.Robots.DobotFeedbackV3Driver(),
        new Native.Robots.FanucHmiDriver(),
        new Native.Robots.JakaStatusDriver(),
        new Native.Robots.KukaEkiDriver(),
        new Native.Robots.UrRtdeDriver(),
        new Native.Robots.YaskawaHsesDriver(),
        new Native.Toyopuc.ToyopucDriver(),
        new Native.Vigor.VigorDriver(),
        new Native.Wecon.WeconIdentityDriver(),
        new Native.Xinje.XinjeExtendedDriver(),
        new Native.Yaskawa.YaskawaMemobusDriver(),
        new Native.Yokogawa.FaM3Driver(),

        new Equipment.CfxDriver(),
        new Equipment.HermesDriver(),
        new Equipment.ScpiDriver(),
        new Equipment.SecsDriver(),
    ];
}
