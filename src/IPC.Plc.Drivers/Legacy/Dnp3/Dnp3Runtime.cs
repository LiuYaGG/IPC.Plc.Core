using System.Runtime.InteropServices;
using System.Runtime.Loader;

namespace IPC.Plc.Communication.Dnp3;

internal static class Dnp3Runtime
{
    private static readonly object LoadLock = new();

    internal static void EnsureAvailable()
    {
        if (!OperatingSystem.IsWindows() || RuntimeInformation.ProcessArchitecture != Architecture.X64)
            throw new PlatformNotSupportedException("The OpenDNP3 adapter requires a Windows x64 process.");

        // The mixed-mode adapter needs the default context. Portable NuGet builds put
        // Windows-specific assets below runtimes, while a win-x64 publish flattens them.
        lock (LoadLock)
        {
            Load("DNP3CLRInterface");
            Load("DNP3CLRAdapter");
        }
    }

    private static void Load(string name)
    {
        var context = AssemblyLoadContext.Default;
        if (context.Assemblies.Any(assembly => assembly.GetName().Name == name))
            return;
        string path = Path.Combine(AppContext.BaseDirectory, name + ".dll");
        if (!File.Exists(path))
            path = Path.Combine(AppContext.BaseDirectory, "runtimes", "win-x64", "native", name + ".dll");
        try
        {
            context.LoadFromAssemblyPath(path);
        }
        catch (Exception ex) when (ex is FileNotFoundException or FileLoadException or BadImageFormatException)
        {
            throw new InvalidOperationException(
                $"Cannot load {name}. Check the OpenDNP3 x64 adapters, Visual C++ runtime and OpenSSL dependencies.", ex);
        }
    }
}
