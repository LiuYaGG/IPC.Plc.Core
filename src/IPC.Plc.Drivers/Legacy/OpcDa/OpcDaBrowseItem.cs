#nullable disable warnings
/*----------------------------------------------------------------
* 项目名称 ：IPC.Plc.Communication.OpcDa
* 项目描述 ：
* 类 名 称 ：OpcDaBrowseItem
* 类 描 述 ：
* 所在的域 ：
* 命名空间 ：IPC.Plc.Communication.OpcDa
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
namespace IPC.Plc.Communication.OpcDa
{
    
    
    
    
    
    
    
    
    
    
    /// <summary>OPC DA 地址空间中的分支或叶节点。 Represents a branch or leaf in the OPC DA address space.</summary>
    public sealed class OpcDaBrowseItem
    {
        /// <summary>获取浏览节点的显示名称。 Gets the display name of the browser node.</summary>
        public string Name { get; set; }
        /// <summary>获取服务器使用的 OPC DA 数据项标识。 Gets the OPC DA item identifier used by the server.</summary>
        public string ItemId { get; set; }
        /// <summary>指示此节点是否为叶节点。 Indicates whether this is a leaf node.</summary>
        public bool IsLeaf { get; set; }
        /// <summary>获取此节点在浏览树中的层级，从 0 开始。 Gets the zero-based depth of this node in the browser tree.</summary>
        public int Level { get; set; }
    }
}
