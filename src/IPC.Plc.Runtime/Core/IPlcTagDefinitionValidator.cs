namespace IPC.Plc.Communication.Core
{
    /// <summary>在连接参数的上下文中检查驱动能否访问标签。 Checks whether a driver can address a tag under the supplied connection settings.</summary>
    public interface IPlcTagDefinitionValidator
    {
        /// <summary>检查标签地址、数据类型及元素范围是否符合驱动要求。 Checks the address, data type and element range against driver requirements.</summary>
        /// <param name="options">与目标设备对应的连接配置。 Connection settings for the target device.</param>
        /// <param name="address">标签地址或符号名。 Tag address or symbol name.</param>
        /// <param name="dataType">标签的逻辑数据类型。 Logical tag data type.</param>
        /// <param name="elementCount">元素数量，字符串使用配置容量。 Element count or configured capacity for a string.</param>
        /// <param name="elementOffset">从标签地址起算的零基元素偏移。 Zero-based element offset from the tag address.</param>
        /// <returns>包含规范地址、可选排序提示和错误信息的校验结果。 Validation outcome with normalized address, optional ordering hints and error details.</returns>
        PlcTagValidationResult ValidateTag(
            PlcConnectionOptions options,
            string address,
            PlcDataType dataType,
            int elementCount,
            int elementOffset);
    }

    /// <summary>包含规范化地址、校验结果和可选的批读排序提示。 Contains the normalized address, validation outcome and optional hints for ordering batch reads.</summary>
    public sealed class PlcTagValidationResult
    {
        private PlcTagValidationResult(bool isValid, string normalizedAddress, string errorMessage)
        {
            IsValid = isValid;
            NormalizedAddress = normalizedAddress ?? string.Empty;
            ErrorMessage = errorMessage ?? string.Empty;
        }

        /// <summary>驱动是否接受此标签定义。 Indicates whether the driver accepts this tag definition.</summary>
        public bool IsValid { get; }
        /// <summary>驱动校验后返回的规范地址。 Canonical address returned by the driver after validation.</summary>
        public string NormalizedAddress { get; }
        /// <summary>校验失败原因，成功时为空。 Reason for rejection, empty on success.</summary>
        public string ErrorMessage { get; }
        // An optional ordering hint supplied by the driver that parsed the address.
        // Drivers without physical addressing keep their configured read order.
        /// <summary>驱动用于归并和排序的地址区标识，未提供时保留配置顺序。 Address area used to group and sort reads. The configured order is retained if omitted.</summary>
        public string? ReadArea { get; private init; }
        /// <summary>同一地址区内的排序位置，单位由驱动决定。 Sort position within the read area, in driver-defined units.</summary>
        public long ReadPosition { get; private init; }

        /// <summary>返回校验成功的地址，保留原有读取顺序。 Returns a valid address without changing the configured read order.</summary>
        /// <param name="normalizedAddress">驱动规范化后的地址。 Address normalized by the driver.</param>
        public static PlcTagValidationResult Valid(string normalizedAddress) =>
            new PlcTagValidationResult(true, normalizedAddress, string.Empty);

        /// <summary>返回校验成功的地址及其物理读取顺序提示。 Returns a valid address with hints for physical read ordering.</summary>
        /// <param name="normalizedAddress">驱动规范化后的地址。 Address normalized by the driver.</param>
        /// <param name="readArea">用于分组读取的存储区标识。 Memory area identifier for grouping reads.</param>
        /// <param name="readPosition">在该存储区内的排序位置。 Sort position within the area.</param>
        public static PlcTagValidationResult Valid(string normalizedAddress, string readArea, long readPosition) =>
            new PlcTagValidationResult(true, normalizedAddress, string.Empty) { ReadArea = readArea, ReadPosition = readPosition };

        /// <summary>保留规范地址和错误原因以报告无效标签。 Reports an invalid tag with its normalized address and rejection reason.</summary>
        /// <param name="normalizedAddress">驱动规范化后的地址。 Address normalized by the driver.</param>
        /// <param name="errorMessage">失败原因。 Reason for failure.</param>
        public static PlcTagValidationResult Invalid(string normalizedAddress, string errorMessage) =>
            new PlcTagValidationResult(false, normalizedAddress, errorMessage);
    }
}
