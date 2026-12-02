using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using RGB.NET.DynamicLightingProxy.Devices;
using RGB.NET.DynamicLightingProxy.Logging;
using RGB.NET.DynamicLightingProxy.Protocol;
using RGB.NET.DynamicLightingProxy.Server;

namespace RGB.NET.DynamicLightingProxy;

/// <summary>
/// Starts the proxy.
/// </summary>
/// <remarks>
/// Arguments: --simulate (simulated devices instead of the ones of Windows), --pipe &lt;name&gt; (another pipe than the one of the protocol).
/// </remarks>
internal static class Program
{
    #region Methods

    private static async Task<int> Main(string[] args)
    {
        bool simulate = args.Contains("--simulate");
        string pipeName = GetValue(args, "--pipe") ?? ProtocolConstants.PIPE_NAME;
        string version = GetVersion();

        using FileLogger logger = new(Path.Combine(Path.GetTempPath(), "RGB.NET.DynamicLightingProxy.log"));
        Server.Log.Starting(logger, version, simulate ? " with simulated devices" : string.Empty);

        await using ILampArrayBackend backend = simulate ? new SimulatedLampArrayBackend() : new WinRtLampArrayBackend(logger);
        await using ProxyServer server = new(backend, new ProxyServerOptions { PipeName = pipeName, ProxyVersion = version }, logger);
        try
        {
            server.Start();
        }
        catch (Win32Exception ex)
        {
            Server.Log.PipeTaken(logger, ex, pipeName);
            return 1;
        }

        // the tray will end it, until then it runs until the process is ended
        await Task.Delay(Timeout.Infinite).ConfigureAwait(false);
        return 0;
    }

    private static string? GetValue(string[] args, string name)
    {
        int index = Array.IndexOf(args, name);
        return (index >= 0) && (index < (args.Length - 1)) ? args[index + 1] : null;
    }

    // without the commit the SDK adds after a '+'
    private static string GetVersion()
    {
        string? version = typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        return version?.Split('+')[0] ?? "0.0.0";
    }

    #endregion
}
