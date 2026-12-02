using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using RGB.NET.DynamicLightingProxy.Devices;
using RGB.NET.DynamicLightingProxy.Server;

namespace RGB.NET.DynamicLightingProxy.Tests.Server;

/// <summary>
/// A proxy with the simulated keyboard and strip on a pipe of its own.
/// </summary>
internal sealed class TestProxy : IAsyncDisposable
{
    #region Properties & Fields

    public string PipeName { get; } = $"RGB.NET.DynamicLightingProxy.Test.{Guid.NewGuid():N}";

    public SimulatedLampArrayBackend Backend { get; } = new(false);

    public ProxyServer Server { get; }

    public LampArrayDescription Keyboard { get; }

    public LampArrayDescription Strip { get; }

    #endregion

    #region Constructors

    public TestProxy(int queueCapacity = 1024)
    {
        Keyboard = Backend.Plug(SimulatedDevices.CreateKeyboard());
        Strip = Backend.Plug(SimulatedDevices.CreateStrip());

        Server = new ProxyServer(Backend, new ProxyServerOptions { PipeName = PipeName, ProxyVersion = "1.2.3", QueueCapacity = queueCapacity }, NullLogger.Instance);
        Server.Start();
    }

    #endregion

    #region Methods

    /// <summary>
    /// The colors of all lamps of the specified device as the protocol sends them.
    /// </summary>
    public static string Colors(LampArrayDescription device, string color) => string.Concat(Enumerable.Repeat(color, device.Lamps.Count));

    /// <summary>
    /// Waits until the specified condition is met, the proxy works on its own threads.
    /// </summary>
    public static async Task WaitForAsync(Func<bool> condition, string what)
    {
        DateTime end = DateTime.UtcNow + TestClient.TIMEOUT;
        while (!condition())
        {
            if (DateTime.UtcNow > end) throw new TimeoutException($"Waited in vain for: {what}");

            await Task.Delay(10);
        }
    }

    public async ValueTask DisposeAsync()
    {
        await Server.DisposeAsync();
        await Backend.DisposeAsync();
    }

    #endregion
}
