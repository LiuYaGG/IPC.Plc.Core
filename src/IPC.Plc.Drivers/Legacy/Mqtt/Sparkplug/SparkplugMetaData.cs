namespace IPC.Plc.Drivers.Mqtt.Sparkplug;

/// <summary>描述 Sparkplug 指标中传输的文件或分片。 Describes a file or part transferred in a Sparkplug metric.</summary>
public sealed class SparkplugMetaData
{
    /// <summary>指示内容是否分为多个部分传输。 Indicates whether the content is transferred in multiple parts.</summary>
    public bool IsMultiPart { get; set; }
    /// <summary>获取或设置文件内容的媒体类型。 Gets or sets the media type of the file content.</summary>
    public string ContentType { get; set; } = string.Empty;
    /// <summary>获取或设置元数据中声明的内容大小，单位为字节。 Gets or sets the declared content size in bytes.</summary>
    public ulong Size { get; set; }
    /// <summary>获取或设置此分片在传输序列中的编号。 Gets or sets the sequence number of this part in the transfer.</summary>
    public ulong SequenceNumber { get; set; }
    /// <summary>获取或设置传输文件的名称。 Gets or sets the name of the transferred file.</summary>
    public string FileName { get; set; } = string.Empty;
    /// <summary>获取或设置文件的类型标识。 Gets or sets the file type identifier.</summary>
    public string FileType { get; set; } = string.Empty;
    /// <summary>获取或设置元数据中记录的 MD5 校验值。 Gets or sets the MD5 checksum recorded in the metadata.</summary>
    public string Md5 { get; set; } = string.Empty;
    /// <summary>获取或设置传输内容的描述。 Gets or sets a description of the transferred content.</summary>
    public string Description { get; set; } = string.Empty;
}
