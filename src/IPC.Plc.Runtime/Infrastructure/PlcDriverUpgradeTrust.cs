using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Communication.Infrastructure;

public static partial class PlcDriverPluginRegistry
{
    private sealed class UpgradeTrust
    {
        public string AssemblyPath { get; set; } = string.Empty;
        public string PayloadSha256 { get; set; } = string.Empty;
        public string PublicKeySha256 { get; set; } = string.Empty;
        public string PackageId { get; set; } = string.Empty;
        public string PackageSha256 { get; set; } = string.Empty;
        public DateTime CreatedUtc { get; set; }
    }

    /// <summary>根据当前信任配置和已保存的升级记录计算恢复缓存键，无需打开升级包。 Computes a recovery cache key from trust settings and saved upgrade receipts without opening the upgrade package.</summary>
    /// <returns>信任状态的 SHA-256 摘要。驱动文件仍须单独校验。 The SHA-256 digest of the trust state. Driver files still require separate verification.</returns>
    public static string GetUpgradeTrustStateSha256()
    {
        lock (SyncRoot)
        {
            string receiptsPath = _trustStorePath + ".upgrades.json";
            string receipts = !string.IsNullOrWhiteSpace(_trustStorePath) && File.Exists(receiptsPath)
                ? File.ReadAllText(receiptsPath) : string.Empty;
            string state = string.Join("\n", _trustStorePath, _trustedPublicKeyPem, _requireSignature, receipts);
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(state)));
        }
    }

    /// <summary>在升级包获得授权、完成校验和解压后，为符合条件的驱动保存升级信任记录。 Persists trust receipts for eligible drivers after upgrade authorization, validation and extraction.</summary>
    /// <param name="payloadDirectory">已解压的升级文件目录。 Directory containing the extracted upgrade files.</param>
    /// <param name="installDirectory">目标安装目录。 The target installation directory.</param>
    /// <param name="packageId">已校验的升级包标识。 Identifier of the validated upgrade package.</param>
    /// <param name="packageSha256">升级包的 SHA-256 摘要。 The SHA-256 digest of the upgrade package.</param>
    /// <param name="previousDirectory">旧安装目录。传入 null 时使用当前已注册的外部驱动。 Previous installation directory. A null value selects the currently registered external drivers.</param>
    /// <returns>本次保存的驱动信任记录数。 The number of driver trust receipts saved.</returns>
    public static int PreserveUpgradeTrust(string payloadDirectory, string installDirectory, string packageId, string packageSha256, string? previousDirectory = null)
    {
        if (string.IsNullOrWhiteSpace(packageId) || packageSha256.Length != 64)
            throw new ArgumentException("升级包身份或摘要无效。");
        lock (SyncRoot)
        {
            if (string.IsNullOrWhiteSpace(_trustStorePath) || string.IsNullOrWhiteSpace(_trustedPublicKeyPem)) return 0;
            string install = Path.TrimEndingDirectorySeparator(Path.GetFullPath(installDirectory));
            string payload = Path.TrimEndingDirectorySeparator(Path.GetFullPath(payloadDirectory));
            string previous = previousDirectory == null ? install : Path.TrimEndingDirectorySeparator(Path.GetFullPath(previousDirectory));
            var receipts = ReadUpgradeTrust();
            int count = 0;
            IEnumerable<string> oldPaths = previousDirectory == null ? Plugins.Values.Where(p => !p.BuiltIn).Select(p => p.AssemblyPath) :
                new[] { Path.Combine(previous, "Drivers"), Path.Combine(previous, "Plugins", "Drivers") }
                    .Where(Directory.Exists).SelectMany(d => Directory.GetFiles(d, "*.dll")).Where(p => !string.IsNullOrEmpty(ResolveManifestPath(p)));
            foreach (string oldPath in oldPaths.Distinct())
            {
                string relative = Path.GetRelativePath(previous, oldPath);
                if (Path.IsPathRooted(relative) || relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar)) continue;
                string nextPath = Path.Combine(payload, relative);
                if (!File.Exists(nextPath)) continue;
                string target = Path.GetFullPath(Path.Combine(install, relative));
                var oldManifest = LoadManifest(ResolveManifestPath(oldPath));
                bool previousTrusted = ValidateSignature(oldPath, oldManifest, out _, out string previousDigest, out string status)
                    && status is "Trusted" or "UpgradeTrusted";
                // A rollback copy lives at a new path. Its existing receipt is bound
                // to the original installation path, the old bytes and the trusted key.
                if (!previousTrusted && (previousDirectory == null || !HasUpgradeTrust(target, oldManifest, previousDigest)))
                    continue;
                string nextManifestPath = ResolveManifestPath(nextPath);
                if (string.IsNullOrEmpty(nextManifestPath)) continue;
                var nextManifest = LoadManifest(nextManifestPath);
                if (string.IsNullOrWhiteSpace(oldManifest.DriverId) || oldManifest.DriverId != nextManifest.DriverId) continue;
                string digest = ComputeSha256(nextPath);
                if (!string.IsNullOrWhiteSpace(nextManifest.AssemblySha256) && NormalizeHex(nextManifest.AssemblySha256) != digest)
                    throw new InvalidOperationException("升级驱动摘要与清单不一致。");
                string payloadHash = UpgradePayloadHash(nextManifest, digest);
                string publicHash = PublicKeyHash();
                receipts.RemoveAll(r => r.AssemblyPath == target && r.PayloadSha256 == payloadHash);
                receipts.Add(new UpgradeTrust { AssemblyPath = target, PayloadSha256 = payloadHash, PublicKeySha256 = publicHash,
                    PackageId = packageId, PackageSha256 = packageSha256, CreatedUtc = DateTime.UtcNow });
                count++;
            }
            if (count > 0)
            {
                WriteSigningFile(_trustStorePath + ".upgrades.json", JsonSerializer.Serialize(receipts));
                System.Diagnostics.Trace.TraceInformation($"DriverUpgradeTrust package={packageId} count={count} sha256={packageSha256}");
            }
            return count;
        }
    }

    private static List<UpgradeTrust> ReadUpgradeTrust()
    {
        string path = _trustStorePath + ".upgrades.json";
        if (string.IsNullOrWhiteSpace(_trustStorePath) || !File.Exists(path)) return new();
        try { return JsonSerializer.Deserialize<List<UpgradeTrust>>(File.ReadAllText(path)) ?? new(); }
        catch (JsonException) { return new(); } // Fail closed: an invalid receipt grants no trust.
    }

    private static string PublicKeyHash()
    {
        using RSA rsa = RSA.Create(); rsa.ImportFromPem(_trustedPublicKeyPem);
        return Convert.ToHexString(SHA256.HashData(rsa.ExportSubjectPublicKeyInfo()));
    }

    private static string UpgradePayloadHash(PlcDriverPluginManifest manifest, string digest) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(BuildSignaturePayload(manifest, digest))));

    private static bool HasUpgradeTrust(string path, PlcDriverPluginManifest manifest, string digest)
    {
        if (string.IsNullOrWhiteSpace(_trustedPublicKeyPem)) return false;
        // BuildSignaturePayload can use the manifest's declared digest. Check it against
        // the actual DLL first, before an inherited-trust receipt is allowed to match.
        if (!string.IsNullOrWhiteSpace(manifest.AssemblySha256) &&
            !string.Equals(NormalizeHex(manifest.AssemblySha256), NormalizeHex(digest), StringComparison.OrdinalIgnoreCase))
            return false;
        string payloadHash = UpgradePayloadHash(manifest, digest);
        string publicHash = PublicKeyHash();
        return ReadUpgradeTrust().Any(r => r.AssemblyPath == Path.GetFullPath(path) && r.PayloadSha256 == payloadHash &&
            r.PublicKeySha256 == publicHash && r.PackageSha256.Length == 64 && !string.IsNullOrWhiteSpace(r.PackageId));
    }
}
