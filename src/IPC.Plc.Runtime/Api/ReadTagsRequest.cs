/*----------------------------------------------------------------
* 项目名称 ：IPC.Runtime.Api
* 项目描述 ：
* 类 名 称 ：ReadTagsRequest
* 类 描 述 ：
* 所在的域 ：
* 命名空间 ：IPC.Runtime.Api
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

namespace IPC.Runtime.Api
{
    
    
    
    
    
    
    
    
    
    /// <summary>一组按顺序查询的标签或分组路径。 Ordered tag or group paths for a cache query.</summary>
    public sealed class ReadTagsRequest
    {
        /// <summary>创建空的批量查询请求。 Creates an empty batch query.</summary>
        public ReadTagsRequest()
        {
            Tags = new List<TagPathDto>();
        }

        /// <summary>依次查询的路径，分组路径可以展开为多个结果。 Paths to query in order. A group path can yield multiple results.</summary>
        public List<TagPathDto> Tags { get; set; }
    }
}
