namespace IPC.Plc.Drivers.Mqtt.Sparkplug;

/// <summary>包含列名、列类型和数据行的 Sparkplug B 数据集。 Represents a Sparkplug B data set with column names, types and rows.</summary>
public sealed class SparkplugDataSet
{
    /// <summary>获取或设置数据集声明的列数。 Gets or sets the declared number of columns in the data set.</summary>
    public uint NumberOfColumns { get; set; }
    /// <summary>按列顺序获取数据集中的列名。 Gets the names of the data set columns in order.</summary>
    public IList<string> Columns { get; } = new List<string>();
    /// <summary>按列顺序获取每一列的 Sparkplug 类型。 Gets each column's Sparkplug type in column order.</summary>
    public IList<SparkplugDataType> Types { get; } = new List<SparkplugDataType>();
    /// <summary>获取组成数据集的各行。 Gets the rows of the data set.</summary>
    public IList<SparkplugDataSetRow> Rows { get; } = new List<SparkplugDataSetRow>();
}

/// <summary>按列顺序保存一行 Sparkplug 数据。 Holds one row of Sparkplug data in column order.</summary>
public sealed class SparkplugDataSetRow
{
    /// <summary>按列顺序获取当前行的单元格值。 Gets the cell values of the current row in column order.</summary>
    public IList<object?> Values { get; } = new List<object?>();
}
