/*----------------------------------------------------------------
* 项目名称 ：IPC.Runtime.Configuration
* 项目描述 ：
* 类 名 称 ：ProjectConfigCloner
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
using System.Collections.Generic;
using IPC.Plc.Communication.Core;

namespace IPC.Runtime.Configuration
{
    
    
    
    
    
    
    
    
    
    /// <summary>复制配置，使运行时与编辑中的工程相互独立。 Copies configuration to isolate the running project from edits.</summary>
    public static class ProjectConfigCloner
    {
        /// <summary>深复制工程配置，源为空时返回新工程。 Deep-copies a project, returning a new project if the source is null.</summary>
        /// <param name="source">要复制的源配置。 Source configuration to copy.</param>
        public static ProjectConfig Clone(ProjectConfig source)
        {
            if (source == null)
                return new ProjectConfig();

            ProjectConfig target = new ProjectConfig
            {
                ProjectId = source.ProjectId,
                Name = source.Name,
                Channels = new List<ChannelConfig>(),
                Devices = new List<DeviceConfig>(),
            };

            if (source.Channels != null)
            {
                for (int i = 0; i < source.Channels.Count; i++)
                {
                    ChannelConfig? channel = CloneChannel(source.Channels[i]);
                    if (channel != null)
                        target.Channels.Add(channel);
                }
            }

            if (source.Devices != null)
            {
                for (int i = 0; i < source.Devices.Count; i++)
                {
                    DeviceConfig? device = CloneDevice(source.Devices[i]);
                    if (device != null)
                        target.Devices.Add(device);
                }
            }


            return target;
        }

        /// <summary>复制通道及调度设置，源为空时返回空引用。 Copies channel and scheduling settings, returning null for a null source.</summary>
        /// <param name="source">要复制的源配置。 Source configuration to copy.</param>
        public static ChannelConfig? CloneChannel(ChannelConfig? source)
        {
            if (source == null)
                return null;

            return new ChannelConfig
            {
                Id = source.Id,
                Name = source.Name,
                Enabled = source.Enabled,
                Protocol = source.Protocol,
                DriverId = source.DriverId,
                MaxConcurrentDevicePolls = source.MaxConcurrentDevicePolls,
                SchedulingWeight = source.SchedulingWeight
            };
        }

        private static DeviceConfig? CloneDevice(DeviceConfig? source)
        {
            if (source == null)
                return null;

            DeviceConfig target = new DeviceConfig
            {
                Id = source.Id,
                ChannelId = source.ChannelId,
                Name = source.Name,
                Enabled = source.Enabled,
                Protocol = source.Protocol,
                Connection = CloneConnection(source.Connection),
                DefaultScanRateMs = source.DefaultScanRateMs,
                FailureRetryDelayMs = source.FailureRetryDelayMs,
                MaxFailureRetryDelayMs = source.MaxFailureRetryDelayMs,
                Tags = new List<TagConfig>(),
                Groups = new List<GroupConfig>()
            };

            if (source.Tags != null)
            {
                for (int i = 0; i < source.Tags.Count; i++)
                {
                    TagConfig? tag = CloneTag(source.Tags[i]);
                    if (tag != null)
                    {
                        tag.DeviceId = target.Id;
                        tag.GroupId = string.Empty;
                        target.Tags.Add(tag);
                    }
                }
            }

            if (source.Groups != null)
            {
                for (int i = 0; i < source.Groups.Count; i++)
                {
                    GroupConfig? group = CloneGroup(source.Groups[i], target.Id);
                    if (group != null)
                        target.Groups.Add(group);
                }
            }

            return target;
        }

        private static GroupConfig? CloneGroup(GroupConfig? source, string deviceId)
        {
            if (source == null)
                return null;

            GroupConfig target = new GroupConfig
            {
                Id = source.Id,
                DeviceId = deviceId,
                Name = source.Name,
                Enabled = source.Enabled,
                ScanRateMs = source.ScanRateMs,
                Tags = new List<TagConfig>()
            };

            if (source.Tags != null)
            {
                for (int i = 0; i < source.Tags.Count; i++)
                {
                    TagConfig? tag = CloneTag(source.Tags[i]);
                    if (tag != null)
                    {
                        tag.DeviceId = deviceId;
                        tag.GroupId = target.Id;
                        target.Tags.Add(tag);
                    }
                }
            }

            return target;
        }

        private static TagConfig? CloneTag(TagConfig? source)
        {
            if (source == null)
                return null;

            return new TagConfig
            {
                Id = source.Id,
                DeviceId = source.DeviceId,
                GroupId = source.GroupId,
                Name = source.Name,
                Address = source.Address,
                MeterAddress = source.MeterAddress,
                MeterDataIdentifier = source.MeterDataIdentifier,
                MeterType = source.MeterType,
                DataType = source.DataType,
                ElementCount = source.ElementCount,
                ElementOffset = source.ElementOffset,
                Enabled = source.Enabled,
                MqttPublishEnabled = source.MqttPublishEnabled,
                AccessMode = source.AccessMode,
                ScanRateMs = source.ScanRateMs,
                Unit = source.Unit,
                PointCode = source.PointCode,
                AssetPath = source.AssetPath,
                BusinessType = source.BusinessType,
                Source = source.Source,
                Precision = source.Precision,
                Scaling = CloneScaling(source.Scaling),
                Cleaning = CloneCleaning(source.Cleaning),
                Alarm = CloneAlarm(source.Alarm),
                Description = source.Description,
                IsVirtual = source.IsVirtual,
                VirtualModel = CloneVirtualModel(source.VirtualModel)
            };
        }

        /// <summary>
        /// 深复制虚拟模型标签配置。
        /// Deep-copies the model settings of a virtual tag.</summary>
        private static VirtualModelTagConfig CloneVirtualModel(VirtualModelTagConfig? source)
        {
            source ??= new VirtualModelTagConfig();
            return new VirtualModelTagConfig
            {
                ModelId = source.ModelId,
                ModelVersion = source.ModelVersion,
                InputName = source.InputName,
                InputNames = source.InputNames,
                OutputName = source.OutputName,
                OutputIndex = source.OutputIndex,
                TriggerMode = source.TriggerMode,
                IntervalMilliseconds = source.IntervalMilliseconds,
                DebounceMilliseconds = source.DebounceMilliseconds,
                MaxInputAgeMilliseconds = source.MaxInputAgeMilliseconds,
                TimeoutMilliseconds = source.TimeoutMilliseconds,
                FailurePolicy = source.FailurePolicy,
                FallbackValue = source.FallbackValue,
                BoolThreshold = source.BoolThreshold,
                Inputs = (source.Inputs ?? []).Select(item => new VirtualModelInputBindingConfig
                {
                    FeatureName = item.FeatureName,
                    TagPath = item.TagPath,
                    Multiplier = item.Multiplier,
                    Offset = item.Offset
                }).ToList()
            };
        }

        private static PlcConnectionOptions CloneConnection(PlcConnectionOptions? source)
        {
            if (source == null)
                return new PlcConnectionOptions();

            return new PlcConnectionOptions
            {
                Protocol = source.Protocol,
                Host = source.Host,
                Port = source.Port,
                Rack = source.Rack,
                Slot = source.Slot,
                TimeoutMilliseconds = source.TimeoutMilliseconds,
                WordOrder = source.WordOrder,
                Transport = source.Transport,
                DataBits = source.DataBits,
                SerialParity = source.SerialParity,
                SerialStopBits = source.SerialStopBits,
                Username = source.Username,
                Password = source.Password,
                OpcUaSecurityPolicy = source.OpcUaSecurityPolicy,
                OpcUaMessageSecurityMode = source.OpcUaMessageSecurityMode,
                OpcUaAutoTrustServerCertificate = source.OpcUaAutoTrustServerCertificate,
                OpcUaScalarStrings = source.OpcUaScalarStrings,
                OpcUaDesktopCertificateStore = source.OpcUaDesktopCertificateStore ?? string.Empty,
                OpcUaQueueSize = source.OpcUaQueueSize,
                OpcDaServerProgId = source.OpcDaServerProgId,
                OpcDaGroupName = source.OpcDaGroupName,
                DriverId = source.DriverId,
                DriverOptionsJson = source.DriverOptionsJson
            };
        }

        /// <summary>复制缩放设置，源为空时使用默认值。 Copies scaling settings, using defaults for a null source.</summary>
        /// <param name="source">要复制的源配置。 Source configuration to copy.</param>
        public static ScalingConfig CloneScaling(ScalingConfig? source)
        {
            if (source == null)
                return ScalingConfig.Default();

            return new ScalingConfig
            {
                Enabled = source.Enabled,
                Multiplier = source.Multiplier,
                Offset = source.Offset,
                ClampEnabled = source.ClampEnabled,
                MinValue = source.MinValue,
                MaxValue = source.MaxValue,
                DecimalPlaces = source.DecimalPlaces
            };
        }

        private static DataCleaningConfig CloneCleaning(DataCleaningConfig? source)
        {
            if (source == null)
                return DataCleaningConfig.Default();

            DataCleaningConfig target = new DataCleaningConfig
            {
                Enabled = source.Enabled,
                OutOfRangeEnabled = source.OutOfRangeEnabled,
                MinValue = source.MinValue,
                MaxValue = source.MaxValue,
                DeadbandEnabled = source.DeadbandEnabled,
                Deadband = source.Deadband,
                DuplicateFilterEnabled = source.DuplicateFilterEnabled,
                SpikeFilterEnabled = source.SpikeFilterEnabled,
                SpikeThreshold = source.SpikeThreshold,
                SpikeWindowSeconds = source.SpikeWindowSeconds,
                EnumMappingEnabled = source.EnumMappingEnabled,
                UnitConversionEnabled = source.UnitConversionEnabled,
                SourceUnit = source.SourceUnit,
                TargetUnit = source.TargetUnit,
                UnitMultiplier = source.UnitMultiplier,
                UnitOffset = source.UnitOffset,
                PreserveLastGoodOnFilter = source.PreserveLastGoodOnFilter,
                ValueScriptEnabled = source.ValueScriptEnabled,
                ValueScriptId = source.ValueScriptId,
                ValueScriptVersion = source.ValueScriptVersion,
                ValueScriptTimeoutMilliseconds = source.ValueScriptTimeoutMilliseconds,
                ValueScriptFailurePolicy = source.ValueScriptFailurePolicy
            };

            if (source.EnumMappings != null)
            {
                for (int i = 0; i < source.EnumMappings.Count; i++)
                {
                    DataCleaningEnumMappingConfig item = source.EnumMappings[i];
                    if (item == null)
                        continue;
                    target.EnumMappings.Add(new DataCleaningEnumMappingConfig
                    {
                        RawValue = item.RawValue,
                        CleanValue = item.CleanValue,
                        Description = item.Description
                    });
                }
            }

            return target;
        }

        /// <summary>复制报警配置，源为空时使用默认值。 Copies alarm settings, using defaults for a null source.</summary>
        /// <param name="source">要复制的源配置。 Source configuration to copy.</param>
        public static TagAlarmConfig CloneAlarm(TagAlarmConfig? source)
        {
            if (source == null)
                return TagAlarmConfig.Default();

            return new TagAlarmConfig
            {
                Enabled = source.Enabled,
                LowLimit = source.LowLimit,
                HighLimit = source.HighLimit,
                LowAlarmMessage = source.LowAlarmMessage,
                HighAlarmMessage = source.HighAlarmMessage,
                WarningDeviation = source.WarningDeviation,
                RequireManualHandling = source.RequireManualHandling,
                LowWarningMessage = source.LowWarningMessage,
                HighWarningMessage = source.HighWarningMessage
            };
        }
    }
}
