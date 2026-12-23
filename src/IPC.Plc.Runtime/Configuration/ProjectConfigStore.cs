/*----------------------------------------------------------------
* 项目名称 ：IPC.Runtime.Configuration
* 项目描述 ：
* 类 名 称 ：ProjectConfigStore
* 类 描 述 ：
* 所在的域 ：
* 命名空间 ：IPC.Runtime.Configuration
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

namespace IPC.Runtime.Configuration
{
    
    
    
    
    
    
    
    
    
    /// <summary>补齐并规范化工程配置。 Fills in defaults and normalizes project settings.</summary>
    public static class ProjectConfigStore
    {
        /// <summary>在原对象上补齐工程各层级的默认值并规范化配置。 Fills in defaults and normalizes the project hierarchy in place.</summary>
        /// <param name="config">要使用的工程配置。 Project configuration to use.</param>
        public static void Normalize(ProjectConfig config)
        {
            if (config == null)
                return;

            if (string.IsNullOrWhiteSpace(config.ProjectId))
                config.ProjectId = Guid.NewGuid().ToString("N");
            if (string.IsNullOrWhiteSpace(config.Name))
                config.Name = "IPC PLC";
            if (config.Devices == null)
                config.Devices = new System.Collections.Generic.List<DeviceConfig>();
            if (config.Channels == null)
                config.Channels = new System.Collections.Generic.List<ChannelConfig>();

            for (int d = 0; d < config.Devices.Count; d++)
            {
                DeviceConfig device = config.Devices[d];
                if (device == null)
                    continue;

                if (string.IsNullOrWhiteSpace(device.Id))
                    device.Id = Guid.NewGuid().ToString("N");
                if (device.Connection == null)
                    device.Connection = new IPC.Plc.Communication.Core.PlcConnectionOptions();
                device.Connection.Protocol = device.Protocol;
                if (device.Protocol == IPC.Plc.Communication.Core.PlcProtocol.ModbusTcp)
                    device.Connection.Transport = IPC.Plc.Communication.Core.NetworkTransport.Tcp;
                if (device.Protocol == IPC.Plc.Communication.Core.PlcProtocol.ModbusUdp)
                    device.Connection.Transport = IPC.Plc.Communication.Core.NetworkTransport.Udp;
                if (device.DefaultScanRateMs <= 0)
                    device.DefaultScanRateMs = 1000;
                if (device.FailureRetryDelayMs <= 0)
                    device.FailureRetryDelayMs = 1000;
                if (device.MaxFailureRetryDelayMs <= 0)
                    device.MaxFailureRetryDelayMs = 30000;
                if (device.MaxFailureRetryDelayMs < device.FailureRetryDelayMs)
                    device.MaxFailureRetryDelayMs = device.FailureRetryDelayMs;
                if (device.Tags == null)
                    device.Tags = new System.Collections.Generic.List<TagConfig>();
                if (device.Groups == null)
                    device.Groups = new System.Collections.Generic.List<GroupConfig>();

                NormalizeTags(device, null, device.Tags);
                for (int g = 0; g < device.Groups.Count; g++)
                {
                    GroupConfig group = device.Groups[g];
                    if (group == null)
                        continue;
                    if (string.IsNullOrWhiteSpace(group.Id))
                        group.Id = Guid.NewGuid().ToString("N");
                    group.DeviceId = device.Id;
                    if (group.Tags == null)
                        group.Tags = new System.Collections.Generic.List<TagConfig>();
                    NormalizeTags(device, group, group.Tags);
                }
            }

            ProjectChannelNormalizer.Normalize(config);
        }

        private static void NormalizeTags(DeviceConfig device, GroupConfig? group, System.Collections.Generic.List<TagConfig>? tags)
        {
            if (tags == null)
                return;

            for (int i = 0; i < tags.Count; i++)
            {
                TagConfig tag = tags[i];
                if (tag == null)
                    continue;
                if (string.IsNullOrWhiteSpace(tag.Id))
                    tag.Id = Guid.NewGuid().ToString("N");
                tag.DeviceId = device.Id;
                tag.GroupId = group == null ? string.Empty : group.Id;
                if (tag.ElementCount <= 0)
                    tag.ElementCount = 1;
                if (tag.FailureRetryDelayMs < 0)
                    tag.FailureRetryDelayMs = 0;
                if (tag.ScanRateMs < 0)
                    tag.ScanRateMs = 0;
                if (tag.Scaling == null)
                    tag.Scaling = ScalingConfig.Default();
                NormalizeCleaning(tag);
                if (tag.Alarm == null)
                    tag.Alarm = TagAlarmConfig.Default();
                NormalizeVirtualModel(tag);
            }
        }

        /// <summary>
        /// 规范化虚拟模型标签参数，同时保持普通标签的向后兼容默认值。
        /// Normalizes model options and bindings for a virtual tag.</summary>
        private static void NormalizeVirtualModel(TagConfig tag)
        {
            tag.VirtualModel ??= new VirtualModelTagConfig();
            tag.VirtualModel.ModelId ??= string.Empty;
            tag.VirtualModel.InputName ??= string.Empty;
            tag.VirtualModel.InputNames ??= string.Empty;
            tag.VirtualModel.OutputName ??= string.Empty;
            tag.VirtualModel.TriggerMode = string.IsNullOrWhiteSpace(tag.VirtualModel.TriggerMode) ? "OnInputChanged" : tag.VirtualModel.TriggerMode.Trim();
            tag.VirtualModel.IntervalMilliseconds = Math.Clamp(tag.VirtualModel.IntervalMilliseconds <= 0 ? 1000 : tag.VirtualModel.IntervalMilliseconds, 100, 3600000);
            tag.VirtualModel.DebounceMilliseconds = Math.Clamp(tag.VirtualModel.DebounceMilliseconds, 0, 10000);
            tag.VirtualModel.MaxInputAgeMilliseconds = Math.Clamp(tag.VirtualModel.MaxInputAgeMilliseconds <= 0 ? 10000 : tag.VirtualModel.MaxInputAgeMilliseconds, 100, 3600000);
            tag.VirtualModel.TimeoutMilliseconds = Math.Clamp(tag.VirtualModel.TimeoutMilliseconds <= 0 ? 1000 : tag.VirtualModel.TimeoutMilliseconds, 10, 30000);
            tag.VirtualModel.OutputIndex = Math.Max(0, tag.VirtualModel.OutputIndex);
            tag.VirtualModel.FailurePolicy = string.IsNullOrWhiteSpace(tag.VirtualModel.FailurePolicy) ? "KeepLastGood" : tag.VirtualModel.FailurePolicy.Trim();
            tag.VirtualModel.FallbackValue ??= string.Empty;
            tag.VirtualModel.Inputs ??= [];
            foreach (VirtualModelInputBindingConfig input in tag.VirtualModel.Inputs)
            {
                input.FeatureName ??= string.Empty;
                input.TagPath = input.TagPath?.Trim() ?? string.Empty;
                if (Math.Abs(input.Multiplier) < 0.000000001D)
                    input.Multiplier = 1D;
            }
            if (tag.IsVirtual)
            {
                tag.AccessMode = TagAccessMode.ReadOnly;
                tag.Address = string.Empty;
                tag.Source = "ONNX";
            }
        }

        private static void NormalizeCleaning(TagConfig tag)
        {
            if (tag.Cleaning == null)
                tag.Cleaning = DataCleaningConfig.Default();

            if (tag.Cleaning.Deadband < 0D)
                tag.Cleaning.Deadband = 0D;
            if (tag.Cleaning.SpikeThreshold < 0D)
                tag.Cleaning.SpikeThreshold = 0D;
            if (tag.Cleaning.SpikeWindowSeconds < 0)
                tag.Cleaning.SpikeWindowSeconds = 0;
            if (Math.Abs(tag.Cleaning.UnitMultiplier) < 0.000000001D)
                tag.Cleaning.UnitMultiplier = 1D;
            tag.Cleaning.SourceUnit = tag.Cleaning.SourceUnit ?? string.Empty;
            tag.Cleaning.TargetUnit = tag.Cleaning.TargetUnit ?? string.Empty;
            tag.Cleaning.ValueScriptId = tag.Cleaning.ValueScriptId ?? string.Empty;
            tag.Cleaning.ValueScriptVersion = Math.Max(0, tag.Cleaning.ValueScriptVersion);
            tag.Cleaning.ValueScriptTimeoutMilliseconds = Math.Clamp(
                tag.Cleaning.ValueScriptTimeoutMilliseconds <= 0 ? 100 : tag.Cleaning.ValueScriptTimeoutMilliseconds,
                10,
                5000);
            tag.Cleaning.ValueScriptFailurePolicy =
                string.IsNullOrWhiteSpace(tag.Cleaning.ValueScriptFailurePolicy)
                    ? "KeepLastGood"
                    : tag.Cleaning.ValueScriptFailurePolicy.Trim();
            if (tag.Cleaning.EnumMappings == null)
                tag.Cleaning.EnumMappings = new System.Collections.Generic.List<DataCleaningEnumMappingConfig>();

            for (int i = 0; i < tag.Cleaning.EnumMappings.Count; i++)
            {
                DataCleaningEnumMappingConfig item = tag.Cleaning.EnumMappings[i];
                if (item == null)
                    continue;
                item.RawValue = item.RawValue ?? string.Empty;
                item.CleanValue = item.CleanValue ?? string.Empty;
                item.Description = item.Description ?? string.Empty;
            }
        }
    }
}
