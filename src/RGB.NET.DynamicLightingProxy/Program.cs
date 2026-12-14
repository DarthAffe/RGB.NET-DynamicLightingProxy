using System;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Threading;
using RGB.NET.DynamicLightingProxy.App;
using RGB.NET.DynamicLightingProxy.Devices;
using RGB.NET.DynamicLightingProxy.Logging;
using RGB.NET.DynamicLightingProxy.Protocol;
using RGB.NET.DynamicLightingProxy.Server;
using RGB.NET.DynamicLightingProxy.Tray;

namespace RGB.NET.DynamicLightingProxy;

/// <summary>
/// Starts the proxy.
/// </summary>
/// <remarks>
/// Arguments: --simulate (simulated devices instead of the ones of Windows), --pipe &lt;name&gt; (another pipe than the one of the protocol).
/// It runs until it's ended through its tray icon or the session ends. A second start with the same pipe ends right away, after it let the running
/// proxy show that it runs.
/// </remarks>
internal static class Program
{
    #region Constants

    private const string NAME = "RGB.NET Dynamic Lighting Proxy";

    #endregion

    #region Methods

    private static int Main(string[] args)
    {
        bool simulate = args.Contains("--simulate");
        string pipeName = GetValue(args, "--pipe") ?? ProtocolConstants.PIPE_NAME;
        string version = GetVersion();

        // a start by the user shows that the proxy runs, its icon is hidden in the overflow of the notification area at first
        bool isStartedByUser = !AppEnvironment.IsStartedWithWindows();

        // one proxy per pipe in the session, a second start leaves, from the start menu it lets the running one show itself
        using Mutex instance = new(true, $@"Local\{pipeName}.Instance", out bool isFirst);
        if (!isFirst)
        {
            if (isStartedByUser)
                TrayIcon.Announce(pipeName);

            return 0;
        }

        using FileLogger logger = new(AppEnvironment.PrepareLogFile());
        Server.Log.Starting(logger, version, simulate ? " with simulated devices" : string.Empty, AppEnvironment.IsPackaged);

        ILampArrayBackend backend = simulate ? new SimulatedLampArrayBackend() : new WinRtLampArrayBackend(logger);
        ProxyServer server = new(backend, new ProxyServerOptions { PipeName = pipeName, ProxyVersion = version }, logger);
        try
        {
            try
            {
                server.Start();
            }
            catch (Win32Exception ex)
            {
                Server.Log.PipeTaken(logger, ex, pipeName);
                return 1;
            }

            using TrayIcon tray = new(pipeName, server.GetStatus, $"{NAME} {version}{(simulate ? " (simulated)" : string.Empty)}", logger.Path, logger);
            tray.Run(isStartedByUser);
        }
        finally
        {
            // gives the claimed devices back to Windows
            server.DisposeAsync().AsTask().GetAwaiter().GetResult();
            backend.DisposeAsync().AsTask().GetAwaiter().GetResult();
            Server.Log.Stopped(logger);
        }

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
