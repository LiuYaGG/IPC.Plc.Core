/*----------------------------------------------------------------
* 项目名称 ：IPC.Runtime.Api
* 项目描述 ：
* 类 名 称 ：ReadTagsResponse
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
    
    
    
    
    
    
    
    
    
    /// <summary>批量查询的汇总状态和逐项结果。 Overall status and individual results of a batch query.</summary>
    public sealed class ReadTagsResponse
    {
        /// <summary>创建结果列表为空的批量响应。 Creates a batch response with an empty result list.</summary>
        public ReadTagsResponse()
        {
            Results = new List<ReadTagResponse>();
        }

        /// <summary>是否所有请求的查询均成功。 Whether every requested query succeeded.</summary>
        public bool Success { get; set; }
        /// <summary>按查询顺序展开的单标签结果，包括失败项。 Individual tag results in query order, including failures.</summary>
        public List<ReadTagResponse> Results { get; set; }
    }
}
