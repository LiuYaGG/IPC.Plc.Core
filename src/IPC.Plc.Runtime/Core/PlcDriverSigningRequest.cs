namespace IPC.Plc.Communication.Core;

/// <summary>提供驱动签名所需的摘要、待签内容和信任信息。 Supplies the digest, payload and trust information for signing a driver.</summary>
public sealed class PlcDriverSigningInfo
{
    /// <summary>待签驱动程序集的 SHA-256 摘要。 SHA-256 digest of the driver assembly to sign.</summary>
    public string AssemblySha256 { get; set; } = string.Empty;
    /// <summary>以 Base64 表示的待签名数据。 Base64-encoded payload to be signed.</summary>
    public string PayloadBase64 { get; set; } = string.Empty;
    /// <summary>宿主信任的 PEM 格式公钥。 PEM-encoded public key trusted by the host.</summary>
    public string TrustedPublicKeyPem { get; set; } = string.Empty;
}

/// <summary>将签名及其公钥与指定驱动程序集关联的请求。 Request associating a signature and its public key with a driver assembly.</summary>
public sealed class PlcDriverSigningRequest
{
    /// <summary>与签名对应的程序集 SHA-256 摘要。 SHA-256 digest of the assembly associated with the signature.</summary>
    public string AssemblySha256 { get; set; } = string.Empty;
    /// <summary>验证该签名的 PEM 格式公钥。 PEM-encoded public key used to verify this signature.</summary>
    public string PublicKeyPem { get; set; } = string.Empty;
    /// <summary>提交用于验证驱动的签名。 Signature submitted for driver verification.</summary>
    public string Signature { get; set; } = string.Empty;
    /// <summary>提交签名的签名者标识。 Identifier of the signer submitting the signature.</summary>
    public string Signer { get; set; } = string.Empty;
}

/// <summary>描述宿主对驱动签名及公钥的要求。 Describes the host's driver signature and public key policy.</summary>
public sealed class PlcDriverTrustPolicy
{
    /// <summary>是否必须提供有效签名才能加载驱动。 Indicates whether loading a driver requires a valid signature.</summary>
    public bool RequireSignature { get; set; }
    /// <summary>宿主是否已经配置验证公钥。 Indicates whether the host has a verification key configured.</summary>
    public bool PublicKeyConfigured { get; set; }
}
