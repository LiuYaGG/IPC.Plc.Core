/*----------------------------------------------------------------
* 项目名称 ：IPC.Runtime.Indexing
* 项目描述 ：
* 类 名 称 ：TagRuntimeIndex
* 类 描 述 ：
* 所在的域 ：
* 命名空间 ：IPC.Runtime.Indexing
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
using IPC.Runtime.Configuration;

namespace IPC.Runtime.Indexing
{
    
    
    
    
    
    
    
    
    
    /// <summary>用通道、设备、分组和标签标识快速查找配置。 Looks up tag settings by channel, device, group and tag identifiers.</summary>
    public sealed class TagRuntimeIndex
    {
        private readonly Dictionary<string, TagConfig> _tagsByIdentity;

        /// <summary>使用工程内的直属和分组标签建立索引。 Builds an index of direct and grouped tags in the project.</summary>
        /// <param name="config">要使用的工程配置。 Project configuration to use.</param>
        public TagRuntimeIndex(ProjectConfig config)
        {
            _tagsByIdentity = new Dictionary<string, TagConfig>();
            Rebuild(config);
        }

        /// <summary>清空旧索引并从工程重新建立标签路径对应关系。 Clears the index and rebuilds tag path mappings from the project.</summary>
        /// <param name="config">要使用的工程配置。 Project configuration to use.</param>
        public void Rebuild(ProjectConfig config)
        {
            _tagsByIdentity.Clear();
            if (config == null || config.Devices == null)
                return;

            for (int d = 0; d < config.Devices.Count; d++)
            {
                DeviceConfig device = config.Devices[d];
                if (device == null)
                    continue;

                if (device.Tags != null)
                {
                    for (int t = 0; t < device.Tags.Count; t++)
                    {
                        TagConfig tag = device.Tags[t];
                        if (tag == null)
                            continue;

                        tag.DeviceId = device.Id;
                        tag.GroupId = string.Empty;
                        string key = TagPath.BuildIdentity(device.ChannelId, device.Id, string.Empty, tag.Id);
                        _tagsByIdentity[key] = tag;
                    }
                }

                if (device.Groups == null)
                    continue;

                for (int g = 0; g < device.Groups.Count; g++)
                {
                    GroupConfig group = device.Groups[g];
                    if (group == null || group.Tags == null)
                        continue;

                    for (int t = 0; t < group.Tags.Count; t++)
                    {
                        TagConfig tag = group.Tags[t];
                        if (tag == null)
                            continue;

                        tag.DeviceId = device.Id;
                        tag.GroupId = group.Id;
                        string key = TagPath.BuildIdentity(device.ChannelId, device.Id, group.Id, tag.Id);
                        _tagsByIdentity[key] = tag;
                    }
                }
            }
        }

        /// <summary>按四段标识查找标签，找到时返回真并输出配置。 Looks up a tag by its four IDs and returns true with the configuration on a match.</summary>
        /// <param name="channelId">通道标识。 Channel ID.</param>
        /// <param name="deviceId">设备标识。 Device ID.</param>
        /// <param name="groupId">分组标识，直属标签传空字符串。 Group ID, empty for direct tags.</param>
        /// <param name="tagId">标签标识。 Tag ID.</param>
        /// <param name="tag">标签配置。 Tag configuration.</param>
        public bool TryGetTag(string channelId, string deviceId, string groupId, string tagId, out TagConfig? tag)
        {
            return _tagsByIdentity.TryGetValue(TagPath.BuildIdentity(channelId, deviceId, groupId, tagId), out tag);
        }
    }
}
