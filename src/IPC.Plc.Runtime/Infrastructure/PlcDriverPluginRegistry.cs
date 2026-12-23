/*----------------------------------------------------------------
* 项目名称 ：IPC.Plc.Communication.Infrastructure
* 项目描述 ：
* 类 名 称 ：PlcDriverPluginRegistry
* 类 描 述 ：
* 所在的域 ：
* 命名空间 ：IPC.Plc.Communication.Infrastructure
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
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Communication.Infrastructure
{
    /// <summary>管理内置驱动、外部插件及其加载和信任策略。 Manages built-in drivers, external plug-ins, loading and trust policies.</summary>
    public static partial class PlcDriverPluginRegistry
    {
        private static readonly object SyncRoot = new object();
        private static readonly Dictionary<string, PluginRegistration> Plugins = new Dictionary<string, PluginRegistration>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, PluginLoadSession> LoadedAssemblies = new Dictionary<string, PluginLoadSession>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> ProbeDirectories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static bool _defaultDirectoriesLoaded;
        private static bool _requireSignature;
        private static string _trustedPublicKeyPem = string.Empty;
        private static string _trustStorePath = string.Empty;

        static PlcDriverPluginRegistry()
        {
            RegisterBuiltIn(new ModbusTcpProtocolDriver());
            RegisterBuiltIn(new ModbusUdpProtocolDriver());
            RegisterBuiltIn(new Dlt645ProtocolDriver());
            RegisterBuiltIn(new Cjt188ProtocolDriver());
            RegisterBuiltIn(new Cjt1882018ProtocolDriver());
            RegisterBuiltIn(new VirtualPlcProtocolDriver());
        }

        /// <summary>通过适配器注册旧版插件，替换同标识的注册项。 Registers a legacy plug-in through an adapter, replacing any registration with the same ID.</summary>
        /// <param name="plugin">旧版驱动插件。传入 null 时不执行操作。 A legacy driver plug-in. A null value is ignored.</param>
        public static void Register(IPlcDriverPlugin? plugin)
        {
            if (plugin == null)
                return;
            Register(new LegacyPlcDriverPluginAdapter(plugin), string.Empty, true, false, new PlcDriverPluginManifest(), null);
        }

        /// <summary>注册协议驱动，替换同标识的注册项。 Registers a protocol driver, replacing any registration with the same ID.</summary>
        /// <param name="driver">协议驱动。传入 null 时不执行操作。 A protocol driver. A null value is ignored.</param>
        public static void Register(IProtocolDriver? driver)
        {
            Register(driver, string.Empty, true, false, new PlcDriverPluginManifest(), null);
        }

        /// <summary>将协议驱动登记为内置驱动，并记录当前运行库版本。 Registers a built-in protocol driver with the current runtime version.</summary>
        /// <param name="driver">协议驱动。传入 null 时不执行操作。 A protocol driver. A null value is ignored.</param>
        public static void RegisterBuiltIn(IProtocolDriver? driver)
        {
            PlcDriverPluginManifest manifest = new PlcDriverPluginManifest
            {
                Version = GetGatewayVersion().ToString()
            };
            Register(driver, string.Empty, true, true, manifest, null);
        }

        /// <summary>配置外部驱动的签名校验策略。已保存的策略文件优先。 Configures signature verification for external drivers. A saved policy file takes precedence.</summary>
        /// <param name="requireSignature">是否要求外部驱动提供受信任的签名。 Whether external drivers must provide a trusted signature.</param>
        /// <param name="trustedPublicKeyPem">PEM 格式的受信任公钥。留空时尝试读取公钥文件。 Trusted public key in PEM format. Leave blank to use the key file if available.</param>
        /// <param name="trustStorePath">公钥文件路径，同时用于定位策略文件。 The public key file path, also used to locate the policy file.</param>
        public static void ConfigureTrustPolicy(bool requireSignature, string trustedPublicKeyPem, string trustStorePath = "")
        {
            lock (SyncRoot)
            {
                _requireSignature = requireSignature;
                _trustStorePath = trustStorePath;
                if (!string.IsNullOrWhiteSpace(trustStorePath) && File.Exists(trustStorePath + ".policy.json"))
                    _requireSignature = JsonSerializer.Deserialize<PlcDriverTrustPolicy>(File.ReadAllText(trustStorePath + ".policy.json"))?.RequireSignature
                        ?? throw new InvalidOperationException("驱动验签策略文件无效。");
                _trustedPublicKeyPem = !string.IsNullOrWhiteSpace(trustedPublicKeyPem) ? trustedPublicKeyPem :
                    !string.IsNullOrWhiteSpace(trustStorePath) && File.Exists(trustStorePath) ? File.ReadAllText(trustStorePath) : string.Empty;
            }
        }

        /// <summary>检查目录中的候选插件，无需加载驱动。 Inspects candidate plug-ins in a directory without loading the drivers.</summary>
        /// <param name="directory">仅扫描此目录下的 DLL 文件。 The directory to scan for DLLs, excluding subdirectories.</param>
        /// <returns>候选插件及其检查结果。目录不存在时返回空列表。 Candidates and inspection results, or an empty list if the directory does not exist.</returns>
        public static IList<PlcDriverPluginCandidate> DiscoverPlugins(string directory)
        {
            List<PlcDriverPluginCandidate> candidates = new List<PlcDriverPluginCandidate>();
            if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
                return candidates;

            string fullDirectory = Path.GetFullPath(directory);
            string[] files = Directory.GetFiles(fullDirectory, "*.dll", SearchOption.TopDirectoryOnly);
            for (int i = 0; i < files.Length; i++)
                candidates.Add(DiscoverPlugin(files[i]));

            return candidates;
        }

        /// <summary>读取插件清单并检查版本和签名，无需注册驱动。 Reads the plug-in manifest and checks version and signature without registering the driver.</summary>
        /// <param name="assemblyPath">插件程序集的文件路径。 File path of the plug-in assembly.</param>
        /// <returns>候选程序集的元数据、状态及错误信息。 Candidate assembly metadata, status and error details.</returns>
        public static PlcDriverPluginCandidate DiscoverPlugin(string assemblyPath)
        {
            PlcDriverPluginCandidate candidate = new PlcDriverPluginCandidate();
            if (string.IsNullOrWhiteSpace(assemblyPath))
            {
                candidate.Status = "Invalid";
                candidate.ErrorMessage = "Assembly path is empty.";
                return candidate;
            }

            string fullPath = Path.GetFullPath(assemblyPath);
            candidate.AssemblyPath = fullPath;
            candidate.ManifestPath = ResolveManifestPath(fullPath);

            try
            {
                AssemblyName assemblyName = AssemblyName.GetAssemblyName(fullPath);
                candidate.DriverId = assemblyName.Name ?? string.Empty;
                candidate.DisplayName = assemblyName.Name ?? string.Empty;
                candidate.Version = (assemblyName.Version ?? new Version(0, 0, 0, 0)).ToString();

                PlcDriverPluginManifest manifest = LoadManifest(candidate.ManifestPath);
                ApplyManifest(candidate, manifest);

                string error;
                candidate.IsVersionCompatible = ValidateVersion(manifest, out error);
                string signatureError;
                candidate.IsSignatureTrusted = ValidateSignature(fullPath, manifest, out signatureError, out string assemblySha256, out string signatureStatus);
                candidate.AssemblySha256 = assemblySha256;
                candidate.SignatureStatus = signatureStatus;
                candidate.SignatureError = signatureError;
                candidate.Signer = manifest.Signer ?? string.Empty;
                candidate.ErrorMessage = !candidate.IsVersionCompatible ? error : signatureError;
                candidate.Status = !candidate.IsVersionCompatible ? "Incompatible" :
                    candidate.IsSignatureTrusted ? "Discovered" : "Untrusted";

                lock (SyncRoot)
                    candidate.IsLoaded = LoadedAssemblies.ContainsKey(fullPath);
            }
            catch (Exception ex)
            {
                candidate.Status = "Invalid";
                candidate.ErrorMessage = ex.Message;
            }

            return candidate;
        }

        /// <summary>检查插件清单声明的版本范围是否兼容当前运行库。 Checks whether the version range in the plug-in manifest supports this runtime.</summary>
        /// <param name="assemblyPath">插件程序集的文件路径。 File path of the plug-in assembly.</param>
        /// <param name="errorMessage">版本不兼容时的原因。 Reason for version incompatibility, if any.</param>
        /// <returns>版本要求满足时为 true。 True if the version requirements are met.</returns>
        public static bool ValidatePluginVersion(string assemblyPath, out string errorMessage)
        {
            PlcDriverPluginManifest manifest = LoadManifest(ResolveManifestPath(Path.GetFullPath(assemblyPath ?? string.Empty)));
            return ValidateVersion(manifest, out errorMessage);
        }

        /// <summary>首次调用时扫描应用目录下的 Drivers 和 Plugins/Drivers 并加载插件。 Scans Drivers and Plugins/Drivers under the application directory and loads plug-ins on the first call.</summary>
        public static void LoadDefaultPlugins()
        {
            lock (SyncRoot)
            {
                if (_defaultDirectoriesLoaded)
                    return;

                _defaultDirectoriesLoaded = true;
            }

            string baseDirectory = AppDomain.CurrentDomain.BaseDirectory;
            LoadPluginsFromDirectory(Path.Combine(baseDirectory, "Drivers"));
            LoadPluginsFromDirectory(Path.Combine(baseDirectory, "Plugins", "Drivers"));
        }

        /// <summary>重新扫描默认驱动目录并加载新增插件。 Rescans the default driver directories and loads newly discovered plug-ins.</summary>
        public static void RefreshDefaultPlugins()
        {
            string baseDirectory = AppDomain.CurrentDomain.BaseDirectory;
            LoadPluginsFromDirectory(Path.Combine(baseDirectory, "Drivers"));
            LoadPluginsFromDirectory(Path.Combine(baseDirectory, "Plugins", "Drivers"));
            lock (SyncRoot)
                _defaultDirectoriesLoaded = true;
        }

        /// <summary>加载目录中具有清单文件的插件。需要逐项结果时请使用 LoadPluginsFromDirectory。 Loads plug-ins with manifests from a directory. Use LoadPluginsFromDirectory for individual results.</summary>
        /// <param name="directory">仅扫描此目录下的 DLL 文件。 The directory to scan for DLLs, excluding subdirectories.</param>
        public static void LoadFromDirectory(string directory)
        {
            LoadPluginsFromDirectory(directory);
        }

        /// <summary>逐个尝试加载目录中具有清单文件的插件。 Attempts to load each plug-in with a manifest in the directory.</summary>
        /// <param name="directory">仅扫描此目录下的 DLL 文件。 The directory to scan for DLLs, excluding subdirectories.</param>
        /// <returns>每个尝试加载的插件对应一项结果。 One result per attempted plug-in load.</returns>
        public static IList<PlcDriverPluginLoadResult> LoadPluginsFromDirectory(string directory)
        {
            List<PlcDriverPluginLoadResult> results = new List<PlcDriverPluginLoadResult>();
            if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
                return results;

            string fullDirectory = Path.GetFullPath(directory);
            lock (SyncRoot)
                ProbeDirectories.Add(fullDirectory);

            IList<PlcDriverPluginCandidate> candidates = DiscoverPlugins(fullDirectory);
            for (int i = 0; i < candidates.Count; i++)
            {
                if (string.IsNullOrWhiteSpace(candidates[i].ManifestPath))
                    continue;
                results.Add(LoadPlugin(candidates[i].AssemblyPath));
            }

            return results;
        }

        /// <summary>校验版本和签名后加载插件。已加载的程序集复用现有注册项。 Checks version and signature before loading a plug-in. Existing registrations are reused for an assembly already loaded.</summary>
        /// <param name="assemblyPath">插件程序集的文件路径。 File path of the plug-in assembly.</param>
        /// <returns>加载状态、注册的驱动标识和错误信息。 Load status, registered driver IDs and any error details.</returns>
        public static PlcDriverPluginLoadResult LoadPlugin(string assemblyPath)
        {
            PlcDriverPluginLoadResult result = new PlcDriverPluginLoadResult();
            if (string.IsNullOrWhiteSpace(assemblyPath))
            {
                result.ErrorMessage = "Assembly path is empty.";
                return result;
            }

            string fullPath = Path.GetFullPath(assemblyPath);
            result.AssemblyPath = fullPath;
            result.ManifestPath = ResolveManifestPath(fullPath);

            lock (SyncRoot)
            {
                PluginLoadSession? existing;
                if (LoadedAssemblies.TryGetValue(fullPath, out existing) && existing != null)
                {
                    result.Success = true;
                    result.DriverIds = new List<string>(existing.DriverIds);
                    return result;
                }
            }

            PlcDriverPluginManifest manifest = LoadManifest(result.ManifestPath);
            string versionError;
            if (!ValidateVersion(manifest, out versionError))
            {
                result.ErrorMessage = versionError;
                return result;
            }

            string signatureError;
            if (!ValidateSignature(fullPath, manifest, out signatureError, out string assemblySha256, out string signatureStatus))
            {
                result.AssemblySha256 = assemblySha256;
                result.SignatureStatus = signatureStatus;
                result.SignatureError = signatureError;
                result.ErrorMessage = signatureError;
                return result;
            }

            result.AssemblySha256 = assemblySha256;
            result.SignatureStatus = signatureStatus;

            PlcDriverPluginLoadContext loadContext = new PlcDriverPluginLoadContext(fullPath);
            PluginLoadSession session = new PluginLoadSession(fullPath, result.ManifestPath, loadContext, manifest);

            try
            {
                Assembly assembly = loadContext.LoadFromAssemblyPath(fullPath);
                IList<IProtocolDriver> drivers = CreateDrivers(assembly, manifest);
                if (drivers.Count == 0)
                    throw new InvalidOperationException("No IProtocolDriver or IPlcDriverPlugin implementation was found.");

                lock (SyncRoot)
                {
                    EnsureNoDuplicateDrivers(drivers, fullPath);
                    for (int i = 0; i < drivers.Count; i++)
                    {
                        IProtocolDriver driver = drivers[i];
                        Register(driver, fullPath, false, false, manifest, session);
                        session.DriverIds.Add(driver.DriverId);
                    }

                    LoadedAssemblies[fullPath] = session;
                }

                result.Success = true;
                result.DriverIds = new List<string>(session.DriverIds);
                return result;
            }
            catch (Exception ex)
            {
                result.ErrorMessage = ex.Message;
                UnloadContext(loadContext);
                return result;
            }
        }

        /// <summary>通过驱动标识移除同一插件程序集注册的所有驱动。 Removes all drivers registered by the plug-in assembly containing the specified driver.</summary>
        /// <param name="driverId">驱动的唯一标识。 The unique driver ID.</param>
        /// <returns>成功移除外部插件时为 true。内置驱动无法卸载。 True when the external plug-in is removed. Built-in drivers cannot be unloaded.</returns>
        public static bool UnloadPlugin(string driverId)
        {
            if (string.IsNullOrWhiteSpace(driverId))
                return false;

            PluginRegistration? registration;
            lock (SyncRoot)
            {
                if (!Plugins.TryGetValue(driverId.Trim(), out registration))
                    return false;
                if (registration.BuiltIn || registration.Session == null)
                    return false;
            }

            return UnloadPluginAssembly(registration.AssemblyPath);
        }

        /// <summary>移除插件程序集的全部注册项并释放加载会话。 Removes all registrations for a plug-in assembly and releases its load session.</summary>
        /// <param name="assemblyPath">插件程序集的文件路径。 File path of the plug-in assembly.</param>
        /// <returns>找到并移除加载会话时为 true。 True if a load session was found and removed.</returns>
        public static bool UnloadPluginAssembly(string assemblyPath)
        {
            if (string.IsNullOrWhiteSpace(assemblyPath))
                return false;

            string fullPath = Path.GetFullPath(assemblyPath);
            PluginLoadSession? session;
            lock (SyncRoot)
            {
                if (!LoadedAssemblies.TryGetValue(fullPath, out session) || session == null)
                    return false;

                for (int i = 0; i < session.DriverIds.Count; i++)
                    Plugins.Remove(session.DriverIds[i]);

                LoadedAssemblies.Remove(fullPath);
            }

            UnloadContext(session.LoadContext);
            return true;
        }

        /// <summary>根据当前驱动文件和清单生成待签名内容。 Prepares the signing payload from the current driver file and its manifest.</summary>
        /// <param name="driverId">驱动的唯一标识。 The unique driver ID.</param>
        /// <returns>程序集摘要、待签名内容及已配置的受信任公钥。 The assembly digest, signing payload and configured trusted public key.</returns>
        public static PlcDriverSigningInfo PrepareDriverSigning(string driverId)
        {
            lock (SyncRoot)
            {
                string assemblyPath = GetSignableDriverPath(driverId);
                PlcDriverPluginManifest manifest = LoadManifest(ResolveManifestPath(assemblyPath));
                string digest = ComputeSha256(assemblyPath);
                manifest.AssemblySha256 = digest;
                return new PlcDriverSigningInfo
                {
                    AssemblySha256 = digest,
                    PayloadBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(BuildSignaturePayload(manifest, digest))),
                    TrustedPublicKeyPem = _trustedPublicKeyPem
                };
            }
        }

        /// <summary>查询当前的驱动签名校验设置。 Queries the current driver signature verification settings.</summary>
        /// <returns>签名要求及公钥配置状态。 Signature requirement and public key configuration status.</returns>
        public static PlcDriverTrustPolicy GetDriverTrustPolicy()
        {
            lock (SyncRoot)
                return new PlcDriverTrustPolicy { RequireSignature = _requireSignature, PublicKeyConfigured = !string.IsNullOrWhiteSpace(_trustedPublicKeyPem) };
        }

        /// <summary>保存驱动签名要求并更新当前策略。 Saves the driver signature requirement and updates the active policy.</summary>
        /// <param name="requireSignature">是否要求外部驱动提供受信任的签名。 Whether external drivers must provide a trusted signature.</param>
        /// <returns>更新后的信任策略。 The updated trust policy.</returns>
        /// <exception cref="InvalidOperationException">尚未配置公钥文件路径。 No public key file path has been configured.</exception>
        public static PlcDriverTrustPolicy SaveDriverTrustPolicy(bool requireSignature)
        {
            lock (SyncRoot)
            {
                if (string.IsNullOrWhiteSpace(_trustStorePath))
                    throw new InvalidOperationException("未配置驱动公钥保存路径。");
                WriteSigningFile(_trustStorePath + ".policy.json", JsonSerializer.Serialize(new PlcDriverTrustPolicy { RequireSignature = requireSignature }));
                _requireSignature = requireSignature;
                foreach (string key in Plugins.Where(p => !p.Value.BuiltIn).Select(p => p.Key).ToArray())
                {
                    PluginRegistration old = Plugins[key];
                    PlcDriverPluginManifest manifest = LoadManifest(ResolveManifestPath(old.AssemblyPath));
                    Plugins[key] = new PluginRegistration(old.Plugin, old.AssemblyPath, false, manifest.Version,
                        manifest.MinGatewayVersion, manifest.MaxGatewayVersion, old.AssemblyPath, manifest, old.LoadContextId, old.Session);
                }
                return GetDriverTrustPolicy();
            }
        }

        /// <summary>核对驱动文件摘要并验证签名，通过后更新驱动清单。 Checks the driver file digest and verifies the signature before updating the driver manifest.</summary>
        /// <param name="driverId">驱动的唯一标识。 The unique driver ID.</param>
        /// <param name="request">驱动文件摘要、公钥、签名及签名人信息。 The driver file digest, public key, signature and signer details.</param>
        public static void ApplyDriverSignature(string driverId, PlcDriverSigningRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.PublicKeyPem) || string.IsNullOrWhiteSpace(request.Signature) ||
                string.IsNullOrWhiteSpace(request.AssemblySha256))
                throw new ArgumentException("请提供完整的驱动签名信息。");
            request.Signer ??= string.Empty;
            string signedAssemblyPath;
            lock (SyncRoot)
            {
                string assemblyPath = GetSignableDriverPath(driverId);
                signedAssemblyPath = assemblyPath;
                string digest = ComputeSha256(assemblyPath);
                if (!string.Equals(digest, request.AssemblySha256, StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("驱动文件已经变化，请重新打开签名弹窗。");
                if (request.PublicKeyPem.Length > 8192 || request.Signature.Length > 2048 || request.Signer.Length > 128)
                    throw new ArgumentException("签名参数长度超出限制。");
                using RSA publicKey = RSA.Create();
                publicKey.ImportFromPem(request.PublicKeyPem);
                if (publicKey.KeySize < 2048 || publicKey.KeySize > 8192)
                    throw new ArgumentException("RSA 密钥长度必须为2048至8192位。");
                string publicPem = publicKey.ExportSubjectPublicKeyInfoPem();
                if (!string.IsNullOrWhiteSpace(_trustedPublicKeyPem))
                {
                    using RSA trusted = RSA.Create();
                    trusted.ImportFromPem(_trustedPublicKeyPem);
                    if (!trusted.ExportSubjectPublicKeyInfo().SequenceEqual(publicKey.ExportSubjectPublicKeyInfo()))
                        throw new ArgumentException("签名密钥与网关已信任的公钥不匹配，请导入对应私钥。");
                }
                else if (string.IsNullOrWhiteSpace(_trustStorePath))
                    throw new InvalidOperationException("未配置驱动公钥保存路径。");

                string manifestPath = ResolveManifestPath(assemblyPath);
                PlcDriverPluginManifest manifest = LoadManifest(manifestPath);
                // Always sign the actual file digest, never a stale digest from an old manifest.
                manifest.AssemblySha256 = digest;
                byte[] payload = Encoding.UTF8.GetBytes(BuildSignaturePayload(manifest, digest));
                if (!publicKey.VerifyData(payload, Convert.FromBase64String(request.Signature), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
                    throw new ArgumentException("驱动签名验证失败，请重新签名。");
                manifest.Signature = request.Signature;
                manifest.SignatureAlgorithm = "RSA-SHA256";
                manifest.Signer = request.Signer.Trim();
                if (string.IsNullOrWhiteSpace(_trustedPublicKeyPem))
                {
                    WriteSigningFile(_trustStorePath, publicPem);
                    _trustedPublicKeyPem = publicPem;
                }
                WriteSigningFile(manifestPath, JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
                // Refresh metadata for every protocol in the assembly without reloading live clients.
                foreach (string key in Plugins.Where(p => !p.Value.BuiltIn && p.Value.AssemblyPath == assemblyPath).Select(p => p.Key).ToArray())
                {
                    PluginRegistration old = Plugins[key];
                    Plugins[key] = new PluginRegistration(old.Plugin, old.AssemblyPath, false, manifest.Version,
                        manifest.MinGatewayVersion, manifest.MaxGatewayVersion, old.AssemblyPath, manifest, old.LoadContextId, old.Session);
                }
            }
            PlcDriverPluginLoadResult loaded = LoadPlugin(signedAssemblyPath);
            if (!loaded.Success) throw new InvalidOperationException("签名已保存，但驱动加载失败：" + loaded.ErrorMessage);
        }

        private static string GetSignableDriverPath(string driverId)
        {
            if (Plugins.TryGetValue(driverId, out PluginRegistration? registration))
            {
                if (registration.BuiltIn) throw new ArgumentException("内置驱动不需要签名。");
                if (!File.Exists(registration.AssemblyPath) || string.IsNullOrWhiteSpace(ResolveManifestPath(registration.AssemblyPath)))
                    throw new ArgumentException("驱动文件或配套清单不存在。");
                return registration.AssemblyPath;
            }
            // Discover metadata without executing an assembly rejected by the trust policy.
            var candidates = FindUnloadedDriverCandidates().Where(c => c.DriverId == driverId).ToArray();
            if (candidates.Length != 1) throw new ArgumentException("驱动不存在或驱动标识不唯一，请刷新驱动列表。");
            return candidates[0].AssemblyPath;
        }

        private static IList<PlcDriverPluginCandidate> FindUnloadedDriverCandidates()
        {
            HashSet<string> directories = new HashSet<string>(ProbeDirectories, StringComparer.OrdinalIgnoreCase);
            List<PlcDriverPluginCandidate> candidates = new List<PlcDriverPluginCandidate>();
            foreach (string directory in directories)
            {
                if (!Directory.Exists(directory)) continue;
                foreach (string path in Directory.GetFiles(directory, "*.dll"))
                {
                    if (LoadedAssemblies.ContainsKey(Path.GetFullPath(path)) || string.IsNullOrWhiteSpace(ResolveManifestPath(path))) continue;
                    candidates.Add(DiscoverPlugin(path));
                }
            }
            return candidates;
        }

        /// <summary>列出已注册的驱动及发现但尚未加载的候选插件。 Lists registered drivers and discovered plug-ins that have yet to load.</summary>
        /// <returns>含加载和签名状态的驱动清单。 Driver inventory including load and signature status.</returns>
        public static IList<PlcDriverPluginInfo> GetDriverInventory()
        {
            var drivers = GetRegisteredDrivers();
            lock (SyncRoot)
            {
                foreach (var candidate in FindUnloadedDriverCandidates())
                    drivers.Add(new PlcDriverPluginInfo
                    {
                        DriverId = candidate.DriverId, DisplayName = candidate.DisplayName, Version = candidate.Version,
                        MinGatewayVersion = candidate.MinGatewayVersion, MaxGatewayVersion = candidate.MaxGatewayVersion,
                        AssemblyPath = candidate.AssemblyPath, AssemblySha256 = candidate.AssemblySha256,
                        SignatureStatus = candidate.SignatureStatus, SignatureError = candidate.ErrorMessage,
                        Signer = candidate.Signer
                    });
            }
            return drivers;
        }

        private static void WriteSigningFile(string path, string content)
        {
            string fullPath = Path.GetFullPath(path);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            string temporary = fullPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try { File.WriteAllText(temporary, content, new UTF8Encoding(false)); File.Move(temporary, fullPath, true); }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }

        /// <summary>从内置及策略允许的驱动程序集中读取设备模板。 Reads embedded device templates from built-in and permitted driver assemblies.</summary>
        /// <returns>各程序集提供的 JSON 模板目录。 JSON template catalogs supplied by the assemblies.</returns>
        public static IReadOnlyList<string> GetDeviceTemplateCatalogs()
        {
            Assembly[] assemblies;
            lock (SyncRoot)
                assemblies = Plugins.Values.Where(p => p.BuiltIn || IsDriverAllowed(p))
                    .Select(p => p.Plugin.GetType().Assembly).Distinct().ToArray();
            var catalogs = new List<string>();
            foreach (var assembly in assemblies)
            {
                using var stream = assembly.GetManifestResourceStream("IPC.Plc.DeviceTemplates.json")
                    ?? assembly.GetManifestResourceStream("IPC.Gateway.DeviceTemplates.json");
                if (stream == null) continue;
                if (stream.Length > 1024 * 1024) throw new InvalidDataException("设备模板目录超过 1 MiB。");
                using var reader = new StreamReader(stream);
                catalogs.Add(reader.ReadToEnd());
            }
            return catalogs;
        }

        private static bool IsDriverAllowed(PluginRegistration driver) =>
            driver.SignatureStatus is not ("Invalid" or "HashMismatch") &&
            (!_requireSignature || driver.SignatureStatus is "Trusted" or "UpgradeTrusted");

        /// <summary>列出当前已注册的驱动。 Lists the currently registered drivers.</summary>
        /// <returns>包含协议、版本和加载信息的驱动列表。 Driver details including protocol, version and load information.</returns>
        public static IList<PlcDriverPluginInfo> GetRegisteredDrivers()
        {
            lock (SyncRoot)
            {
                List<PlcDriverPluginInfo> drivers = new List<PlcDriverPluginInfo>();
                foreach (PluginRegistration registration in Plugins.Values)
                {
                    drivers.Add(new PlcDriverPluginInfo
                    {
                        DriverId = registration.Plugin.DriverId,
                        DisplayName = registration.Plugin.DisplayName,
                        Protocol = registration.Plugin.Protocol.ToString(),
                        Version = registration.Version,
                        MinGatewayVersion = registration.MinGatewayVersion,
                        MaxGatewayVersion = registration.MaxGatewayVersion,
                        AssemblyPath = registration.AssemblyPath,
                        AssemblySha256 = registration.AssemblySha256,
                        SignatureStatus = registration.SignatureStatus,
                        SignatureError = registration.SignatureError,
                        Signer = registration.Signer,
                        LoadContextId = registration.LoadContextId,
                        BuiltIn = registration.BuiltIn,
                        ConnectionParameters = CloneConnectionParameters(registration.ConnectionParameters),
                        TagAddressExamples = new Dictionary<PlcDataType, string>(registration.TagAddressExamples),
                        Capabilities = registration.Capabilities.Clone()
                    });
                }
                return drivers;
            }
        }

        /// <summary>检查找到的外部驱动是否满足当前签名策略。 Checks whether a matching external driver meets the current signature policy.</summary>
        /// <param name="options">目标设备的连接和驱动配置。 Connection and driver settings for the target device.</param>
        /// <param name="protocol">未指定驱动标识时用于查找驱动的协议。 Protocol used to locate a driver when no driver ID is given.</param>
        /// <exception cref="PlcProtocolException">已注册的外部驱动未通过策略检查。 The registered external driver failed the policy check.</exception>
        public static void EnsureDriverAllowed(PlcConnectionOptions? options, PlcProtocol protocol)
        {
            lock (SyncRoot)
            {
                PluginRegistration? driver = null;
                if (!string.IsNullOrWhiteSpace(options?.DriverId)) Plugins.TryGetValue(options.DriverId.Trim(), out driver);
                else driver = FindDriverByProtocol(protocol);
                if (driver != null && !driver.BuiltIn && !IsDriverAllowed(driver))
                    throw new PlcProtocolException(PlcReadFailureScope.Device, "协议驱动未通过签名验证，已禁用：" + driver.Plugin.DisplayName, "DRIVER_SIGNATURE_REQUIRED");
            }
        }

        internal static bool IsDriverAvailable(PlcConnectionOptions? options, PlcProtocol protocol)
        {
            if (options == null || !TryGetCapabilities(options, protocol, out _)) return false;
            try { EnsureDriverAllowed(options, protocol); return true; }
            catch (PlcProtocolException) { return false; }
        }

        /// <summary>查找插件驱动执行本地诊断时使用的资源标识。 Looks up the resource key used by a plug-in driver for local diagnostics.</summary>
        /// <param name="options">目标设备的连接和驱动配置。 Connection and driver settings for the target device.</param>
        /// <returns>诊断资源标识，驱动未提供可用资源时为 null。 The diagnostic resource key, or null if the driver provides no usable resource.</returns>
        public static string? GetLocalDiagnosticResourceKey(PlcConnectionOptions options)
        {
            if (options.Protocol != PlcProtocol.Plugin || string.IsNullOrWhiteSpace(options.DriverId)) return null;
            IPlcLocalDiagnosticResource resource;
            string driverId;
            lock (SyncRoot)
            {
                if (!Plugins.TryGetValue(options.DriverId.Trim(), out var registration) ||
                    registration.Plugin.Protocol != options.Protocol ||
                    (!registration.BuiltIn && !IsDriverAllowed(registration)) ||
                    registration.Plugin is not IPlcLocalDiagnosticResource local) return null;
                resource = local;
                driverId = registration.Plugin.DriverId;
            }
            string id = resource.GetLocalDiagnosticResourceId(options);
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("驱动未提供有效的本地诊断资源标识。");
            return $"local|{driverId.Length}:{driverId}|{id}";
        }

        /// <summary>尝试通过匹配的驱动创建客户端。 Attempts to create a client through a matching driver.</summary>
        /// <param name="options">目标设备的连接和驱动配置。 Connection and driver settings for the target device.</param>
        /// <param name="client">成功时为新客户端，未匹配时为 null。 The new client on success, or null when no driver matches.</param>
        /// <returns>成功创建客户端时为 true。 True if a client was created.</returns>
        public static bool TryCreateClient(PlcConnectionOptions options, out IPlcClient? client)
        {
            client = null;
            if (options == null)
                throw new ArgumentNullException("options");

            EnsureDriverAllowed(options, options.Protocol);
            string driverId = options.DriverId;

            PluginRegistration? registration;
            lock (SyncRoot)
            {
                if (!string.IsNullOrWhiteSpace(driverId))
                {
                    if (!Plugins.TryGetValue(driverId.Trim(), out registration))
                        return false;
                }
                else
                {
                    registration = FindDriverByProtocol(options);
                    if (registration == null)
                        return false;
                }
            }

            if (!registration.Plugin.Supports(options))
                return false;

            client = registration.Plugin.CreateClient(options);
            if (client == null)
                throw new InvalidOperationException("PLC protocol driver returned an empty client: " + registration.Plugin.DriverId);
            return true;
        }

        /// <summary>尝试使用对应驱动校验点位定义。 Attempts to validate a tag definition using the matching driver.</summary>
        /// <param name="options">目标设备的连接和驱动配置。 Connection and driver settings for the target device.</param>
        /// <param name="address">待校验的点位地址。 The tag address to validate.</param>
        /// <param name="dataType">配置的 PLC 数据类型。 The configured PLC data type.</param>
        /// <param name="elementCount">点位的元素数量或字符串容量。 The element count or string capacity of the tag.</param>
        /// <param name="elementOffset">相对地址的起始元素偏移，从 0 开始。 The zero-based element offset from the address.</param>
        /// <param name="result">校验结论及错误信息。 The validation result and any error details.</param>
        /// <returns>找到并调用校验器时为 true。点位是否有效请查看 result。 True if a validator ran. Inspect result to determine tag validity.</returns>
        public static bool TryValidateTag(
            PlcConnectionOptions options,
            string address,
            PlcDataType dataType,
            int elementCount,
            int elementOffset,
            out PlcTagValidationResult result)
        {
            if (options == null)
                throw new ArgumentNullException(nameof(options));
            return TryValidateTag(options, options.Protocol, address, dataType, elementCount, elementOffset, out result);
        }

        /// <summary>尝试使用对应驱动校验点位定义。 Attempts to validate a tag definition using the matching driver.</summary>
        /// <param name="options">目标设备的连接和驱动配置。 Connection and driver settings for the target device.</param>
        /// <param name="protocol">未指定驱动标识时用于查找驱动的协议。 Protocol used to locate a driver when no driver ID is given.</param>
        /// <param name="address">待校验的点位地址。 The tag address to validate.</param>
        /// <param name="dataType">配置的 PLC 数据类型。 The configured PLC data type.</param>
        /// <param name="elementCount">点位的元素数量或字符串容量。 The element count or string capacity of the tag.</param>
        /// <param name="elementOffset">相对地址的起始元素偏移，从 0 开始。 The zero-based element offset from the address.</param>
        /// <param name="result">校验结论及错误信息。 The validation result and any error details.</param>
        /// <returns>找到并调用校验器时为 true。点位是否有效请查看 result。 True if a validator ran. Inspect result to determine tag validity.</returns>
        public static bool TryValidateTag(
            PlcConnectionOptions options,
            PlcProtocol protocol,
            string address,
            PlcDataType dataType,
            int elementCount,
            int elementOffset,
            out PlcTagValidationResult result)
        {
            if (options == null)
                throw new ArgumentNullException(nameof(options));

            PluginRegistration? registration;
            lock (SyncRoot)
            {
                if (!string.IsNullOrWhiteSpace(options.DriverId))
                    Plugins.TryGetValue(options.DriverId.Trim(), out registration);
                else
                    registration = FindDriverByProtocol(protocol);
            }

            if (registration?.Plugin is not IPlcTagDefinitionValidator validator ||
                (protocol == PlcProtocol.Plugin && registration.Plugin.Protocol != protocol))
            {
                result = PlcTagValidationResult.Invalid((address ?? string.Empty).Trim(), "协议驱动未提供标签校验能力。");
                return false;
            }

            result = validator.ValidateTag(options, address, dataType, elementCount, elementOffset);
            return true;
        }

        /// <summary>尝试获取匹配驱动声明的客户端能力。 Looks up the client capabilities advertised by the matching driver.</summary>
        /// <param name="options">目标设备的连接和驱动配置。 Connection and driver settings for the target device.</param>
        /// <param name="capabilities">驱动能力的副本。未匹配时使用连接协议的默认能力。 A copy of driver capabilities, falling back to the connection protocol defaults if unmatched.</param>
        /// <returns>从已注册驱动取得能力信息时为 true。 True when capabilities came from a registered driver.</returns>
        public static bool TryGetCapabilities(PlcConnectionOptions options, out PlcClientCapabilities capabilities)
        {
            if (options == null)
                throw new ArgumentNullException(nameof(options));
            return TryGetCapabilities(options, options.Protocol, out capabilities);
        }

        /// <summary>尝试获取匹配驱动声明的客户端能力。 Looks up the client capabilities advertised by the matching driver.</summary>
        /// <param name="options">目标设备的连接和驱动配置。 Connection and driver settings for the target device.</param>
        /// <param name="protocol">未指定驱动标识时用于查找驱动的协议。 Protocol used to locate a driver when no driver ID is given.</param>
        /// <param name="capabilities">驱动能力的副本。未匹配时使用连接协议的默认能力。 A copy of driver capabilities, falling back to the connection protocol defaults if unmatched.</param>
        /// <returns>从已注册驱动取得能力信息时为 true。 True when capabilities came from a registered driver.</returns>
        public static bool TryGetCapabilities(
            PlcConnectionOptions options,
            PlcProtocol protocol,
            out PlcClientCapabilities capabilities)
        {
            if (options == null)
                throw new ArgumentNullException(nameof(options));

            PluginRegistration? registration;
            lock (SyncRoot)
            {
                if (!string.IsNullOrWhiteSpace(options.DriverId))
                    Plugins.TryGetValue(options.DriverId.Trim(), out registration);
                else
                    registration = FindDriverByProtocol(protocol);
            }

            if (registration == null || (protocol == PlcProtocol.Plugin && registration.Plugin.Protocol != protocol))
            {
                capabilities = PlcClientCapabilityCatalog.ForProtocol(options.Protocol);
                return false;
            }

            capabilities = registration.Capabilities.Clone();
            return true;
        }

        private static void Register(IProtocolDriver? plugin, string assemblyPath, bool allowReplace, bool builtIn, PlcDriverPluginManifest? manifest, PluginLoadSession? session)
        {
            if (plugin == null)
                return;

            string driverId = plugin.DriverId;
            if (string.IsNullOrWhiteSpace(driverId))
                throw new InvalidOperationException("PLC protocol driver DriverId cannot be empty.");

            string key = driverId.Trim();
            string normalizedAssemblyPath = assemblyPath ?? string.Empty;
            lock (SyncRoot)
            {
                if (!allowReplace && Plugins.ContainsKey(key))
                    throw new InvalidOperationException("PLC protocol driver already exists: " + key);

                Plugins[key] = new PluginRegistration(
                    plugin,
                    normalizedAssemblyPath,
                    builtIn,
                    manifest == null ? string.Empty : manifest.Version,
                    manifest == null ? string.Empty : manifest.MinGatewayVersion,
                    manifest == null ? string.Empty : manifest.MaxGatewayVersion,
                    normalizedAssemblyPath,
                    manifest,
                    session == null ? string.Empty : session.Id,
                    session);
            }
        }

        private static PluginRegistration? FindDriverByProtocol(PlcConnectionOptions options)
        {
            if (options.Protocol == PlcProtocol.Plugin) return null;
            foreach (PluginRegistration registration in Plugins.Values)
            {
                if (registration == null || registration.Plugin == null)
                    continue;
                if (registration.Plugin.Protocol == options.Protocol && registration.Plugin.Supports(options))
                    return registration;
            }

            return null;
        }

        private static PluginRegistration? FindDriverByProtocol(PlcProtocol protocol)
        {
            // Multiple independent drivers share the Plugin enum. Only an exact driver ID identifies one.
            if (protocol == PlcProtocol.Plugin) return null;
            foreach (PluginRegistration registration in Plugins.Values)
            {
                if (registration?.Plugin?.Protocol == protocol)
                    return registration;
            }

            return null;
        }

        private static IList<IProtocolDriver> CreateDrivers(Assembly assembly, PlcDriverPluginManifest manifest)
        {
            List<IProtocolDriver> drivers = new List<IProtocolDriver>();
            Type protocolDriverType = typeof(IProtocolDriver);
            Type pluginType = typeof(IPlcDriverPlugin);
            Type?[] types;
            try
            {
                types = assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                types = ex.Types;
            }

            for (int i = 0; i < types.Length; i++)
            {
                Type? type = types[i];
                if (type == null || type.IsAbstract || type.IsInterface)
                    continue;
                if (type.GetConstructor(Type.EmptyTypes) == null)
                    continue;
                if (!string.IsNullOrWhiteSpace(manifest.EntryType) &&
                    !string.Equals(type.FullName, manifest.EntryType, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (protocolDriverType.IsAssignableFrom(type))
                {
                    IProtocolDriver? driver = Activator.CreateInstance(type) as IProtocolDriver;
                    if (driver == null)
                        throw new InvalidOperationException("PLC protocol driver could not be created: " + type.FullName);
                    drivers.Add(driver);
                    continue;
                }

                if (pluginType.IsAssignableFrom(type))
                {
                    IPlcDriverPlugin? plugin = Activator.CreateInstance(type) as IPlcDriverPlugin;
                    if (plugin == null)
                        throw new InvalidOperationException("Legacy PLC driver plugin could not be created: " + type.FullName);
                    drivers.Add(new LegacyPlcDriverPluginAdapter(plugin));
                }
            }

            return drivers;
        }

        private static void EnsureNoDuplicateDrivers(IList<IProtocolDriver> drivers, string assemblyPath)
        {
            for (int i = 0; i < drivers.Count; i++)
            {
                IProtocolDriver driver = drivers[i];
                if (driver == null || string.IsNullOrWhiteSpace(driver.DriverId))
                    throw new InvalidOperationException("PLC protocol driver DriverId cannot be empty.");

                PluginRegistration? existing;
                if (Plugins.TryGetValue(driver.DriverId.Trim(), out existing) && existing != null)
                {
                    if (!string.Equals(existing.AssemblyPath, assemblyPath, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("PLC protocol driver already exists: " + driver.DriverId);
                }
            }
        }

        private static string ResolveManifestPath(string assemblyPath)
        {
            if (string.IsNullOrWhiteSpace(assemblyPath))
                return string.Empty;

            string directory = Path.GetDirectoryName(assemblyPath) ?? string.Empty;
            string fileName = Path.GetFileNameWithoutExtension(assemblyPath);
            string[] candidates = new[]
            {
                Path.Combine(directory, fileName + ".ipc-driver.json"),
                Path.Combine(directory, "ipc-driver.json"),
                Path.Combine(directory, fileName + ".json")
            };

            for (int i = 0; i < candidates.Length; i++)
            {
                if (File.Exists(candidates[i]))
                    return Path.GetFullPath(candidates[i]);
            }

            return string.Empty;
        }

        private static PlcDriverPluginManifest LoadManifest(string manifestPath)
        {
            if (string.IsNullOrWhiteSpace(manifestPath) || !File.Exists(manifestPath))
                return new PlcDriverPluginManifest();

            try
            {
                string json = File.ReadAllText(manifestPath);
                PlcDriverPluginManifest? manifest = JsonSerializer.Deserialize<PlcDriverPluginManifest>(
                    json,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                return manifest ?? new PlcDriverPluginManifest();
            }
            catch
            {
                return new PlcDriverPluginManifest();
            }
        }

        private static void ApplyManifest(PlcDriverPluginCandidate candidate, PlcDriverPluginManifest? manifest)
        {
            if (manifest == null)
                return;

            if (!string.IsNullOrWhiteSpace(manifest.DriverId))
                candidate.DriverId = manifest.DriverId;
            if (!string.IsNullOrWhiteSpace(manifest.DisplayName))
                candidate.DisplayName = manifest.DisplayName;
            if (!string.IsNullOrWhiteSpace(manifest.Version))
                candidate.Version = manifest.Version;
            candidate.MinGatewayVersion = manifest.MinGatewayVersion ?? string.Empty;
            candidate.MaxGatewayVersion = manifest.MaxGatewayVersion ?? string.Empty;
        }

        private static bool ValidateSignature(string assemblyPath, PlcDriverPluginManifest? manifest, out string errorMessage, out string assemblySha256, out string signatureStatus)
        {
            errorMessage = string.Empty;
            assemblySha256 = ComputeSha256(assemblyPath);
            manifest ??= new PlcDriverPluginManifest();
            bool requireSignature;
            string publicKeyPem;
            lock (SyncRoot)
            {
                requireSignature = _requireSignature;
                publicKeyPem = _trustedPublicKeyPem;
            }

            if (HasUpgradeTrust(assemblyPath, manifest, assemblySha256))
            {
                signatureStatus = "UpgradeTrusted";
                return true;
            }
            if (!string.IsNullOrWhiteSpace(manifest.AssemblySha256) &&
                !string.Equals(NormalizeHex(manifest.AssemblySha256), NormalizeHex(assemblySha256), StringComparison.OrdinalIgnoreCase))
            {
                signatureStatus = "HashMismatch";
                errorMessage = "Driver assembly SHA256 does not match the manifest.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(manifest.Signature))
            {
                signatureStatus = requireSignature ? "Missing" : "Unsigned";
                if (!requireSignature)
                    return true;

                errorMessage = "Driver signature is required but missing.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(publicKeyPem))
            {
                signatureStatus = requireSignature ? "Untrusted" : "Unverified";
                if (!requireSignature)
                    return true;

                errorMessage = "Driver signature is present but no trusted public key is configured.";
                return false;
            }

            try
            {
                byte[] payload = Encoding.UTF8.GetBytes(BuildSignaturePayload(manifest, assemblySha256));
                byte[] signature = Convert.FromBase64String(manifest.Signature.Trim());
                using RSA rsa = RSA.Create();
                rsa.ImportFromPem(publicKeyPem);
                bool verified = rsa.VerifyData(payload, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                signatureStatus = verified ? "Trusted" : "Invalid";
                if (verified)
                    return true;

                errorMessage = "Driver signature verification failed.";
                return false;
            }
            catch (Exception ex)
            {
                signatureStatus = "Invalid";
                errorMessage = ex.Message;
                return false;
            }
        }

        private static bool ValidateVersion(PlcDriverPluginManifest? manifest, out string errorMessage)
        {
            errorMessage = string.Empty;
            if (manifest == null)
                return true;

            Version gatewayVersion = GetGatewayVersion();
            Version? minVersion;
            if (!string.IsNullOrWhiteSpace(manifest.MinGatewayVersion) &&
                Version.TryParse(manifest.MinGatewayVersion, out minVersion) &&
                gatewayVersion < minVersion)
            {
                errorMessage = "Gateway version " + gatewayVersion + " is lower than plugin minimum " + minVersion + ".";
                return false;
            }

            Version? maxVersion;
            if (!string.IsNullOrWhiteSpace(manifest.MaxGatewayVersion) &&
                Version.TryParse(manifest.MaxGatewayVersion, out maxVersion) &&
                gatewayVersion > maxVersion)
            {
                errorMessage = "Gateway version " + gatewayVersion + " is higher than plugin maximum " + maxVersion + ".";
                return false;
            }

            return true;
        }

        private static Version GetGatewayVersion()
        {
            return typeof(PlcDriverPluginRegistry).Assembly.GetName().Version ?? new Version(0, 0, 0, 0);
        }

        private static string ComputeSha256(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                return string.Empty;

            using FileStream stream = File.OpenRead(path);
            byte[] hash = SHA256.HashData(stream);
            return Convert.ToHexString(hash).ToLowerInvariant();
        }

        private static string BuildSignaturePayload(PlcDriverPluginManifest manifest, string assemblySha256)
        {
            return string.Join(
                "\n",
                manifest.DriverId ?? string.Empty,
                manifest.Version ?? string.Empty,
                NormalizeHex(string.IsNullOrWhiteSpace(manifest.AssemblySha256) ? assemblySha256 : manifest.AssemblySha256),
                manifest.MinGatewayVersion ?? string.Empty,
                manifest.MaxGatewayVersion ?? string.Empty);
        }

        private static string NormalizeHex(string value)
        {
            return new string((value ?? string.Empty)
                .Where(char.IsLetterOrDigit)
                .Select(char.ToLowerInvariant)
                .ToArray());
        }

        private static IList<PlcConnectionParameterDefinition> ResolveConnectionParameters(IProtocolDriver plugin)
        {
            IProtocolDriverMetadata? metadata = plugin as IProtocolDriverMetadata;
            IList<PlcConnectionParameterDefinition>? parameters = metadata == null
                ? PlcConnectionParameterCatalog.ForProtocol(plugin.Protocol)
                : metadata.GetConnectionParameters();

            return CloneConnectionParameters(parameters);
        }

        private static PlcClientCapabilities ResolveCapabilities(IProtocolDriver plugin)
        {
            IPlcClientCapabilityProvider? provider = plugin as IPlcClientCapabilityProvider;
            PlcClientCapabilities? capabilities = provider == null ? null : provider.GetCapabilities();
            return PlcClientCapabilityCatalog.Normalize(capabilities, plugin.Protocol);
        }

        private static IList<PlcConnectionParameterDefinition> CloneConnectionParameters(IList<PlcConnectionParameterDefinition>? parameters)
        {
            List<PlcConnectionParameterDefinition> result = new List<PlcConnectionParameterDefinition>();
            if (parameters == null)
                return result;

            foreach (PlcConnectionParameterDefinition parameter in parameters)
            {
                if (parameter == null || string.IsNullOrWhiteSpace(parameter.Key))
                    continue;

                result.Add(new PlcConnectionParameterDefinition
                {
                    Key = parameter.Key,
                    Label = parameter.Label,
                    ParameterType = parameter.ParameterType,
                    Group = parameter.Group,
                    DefaultValue = parameter.DefaultValue,
                    Placeholder = parameter.Placeholder,
                    HelpText = parameter.HelpText,
                    Unit = parameter.Unit,
                    Required = parameter.Required,
                    Secret = parameter.Secret,
                    Advanced = parameter.Advanced,
                    ReadOnly = parameter.ReadOnly,
                    Min = parameter.Min,
                    Max = parameter.Max,
                    UdpDefaultPort = parameter.UdpDefaultPort,
                    Options = parameter.Options == null ? new List<string>() : new List<string>(parameter.Options)
                });
            }

            return result;
        }

        private static void UnloadContext(PlcDriverPluginLoadContext? loadContext)
        {
            if (loadContext == null)
                return;

            loadContext.Unload();
            for (int i = 0; i < 3; i++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
        }

        private sealed class PluginRegistration
        {
            public PluginRegistration(
                IProtocolDriver plugin,
                string assemblyPath,
                bool builtIn,
                string version,
                string minGatewayVersion,
                string maxGatewayVersion,
                string signatureAssemblyPath,
                PlcDriverPluginManifest? manifest,
                string loadContextId,
                PluginLoadSession? session)
            {
                Plugin = plugin;
                AssemblyPath = assemblyPath;
                BuiltIn = builtIn;
                Version = version ?? string.Empty;
                MinGatewayVersion = minGatewayVersion ?? string.Empty;
                MaxGatewayVersion = maxGatewayVersion ?? string.Empty;
                ValidateSignature(signatureAssemblyPath, manifest, out string signatureError, out string assemblySha256, out string signatureStatus);
                AssemblySha256 = assemblySha256;
                SignatureStatus = builtIn ? "BuiltIn" : signatureStatus;
                SignatureError = builtIn ? string.Empty : signatureError;
                Signer = manifest?.Signer ?? string.Empty;
                ConnectionParameters = ResolveConnectionParameters(plugin);
                TagAddressExamples = plugin is IProtocolDriverMetadata metadata
                    ? new Dictionary<PlcDataType, string>(metadata.GetTagAddressExamples())
                    : new Dictionary<PlcDataType, string>();
                Capabilities = ResolveCapabilities(plugin);
                LoadContextId = loadContextId ?? string.Empty;
                Session = session;
            }

            public IProtocolDriver Plugin { get; private set; }
            public string AssemblyPath { get; private set; }
            public bool BuiltIn { get; private set; }
            public string Version { get; private set; }
            public string MinGatewayVersion { get; private set; }
            public string MaxGatewayVersion { get; private set; }
            public string AssemblySha256 { get; private set; }
            public string SignatureStatus { get; private set; }
            public string SignatureError { get; private set; }
            public string Signer { get; private set; }
            public IList<PlcConnectionParameterDefinition> ConnectionParameters { get; private set; }
            public IReadOnlyDictionary<PlcDataType, string> TagAddressExamples { get; }
            public PlcClientCapabilities Capabilities { get; private set; }
            public string LoadContextId { get; private set; }
            public PluginLoadSession? Session { get; private set; }
        }

        private sealed class PluginLoadSession
        {
            public PluginLoadSession(string assemblyPath, string manifestPath, PlcDriverPluginLoadContext loadContext, PlcDriverPluginManifest manifest)
            {
                Id = Guid.NewGuid().ToString("N");
                AssemblyPath = assemblyPath ?? string.Empty;
                ManifestPath = manifestPath ?? string.Empty;
                LoadContext = loadContext;
                Manifest = manifest ?? new PlcDriverPluginManifest();
                DriverIds = new List<string>();
            }

            public string Id { get; private set; }
            public string AssemblyPath { get; private set; }
            public string ManifestPath { get; private set; }
            public PlcDriverPluginLoadContext LoadContext { get; private set; }
            public PlcDriverPluginManifest Manifest { get; private set; }
            public List<string> DriverIds { get; private set; }
        }
    }
}
