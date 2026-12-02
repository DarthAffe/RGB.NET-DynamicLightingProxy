using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace RGB.NET.DynamicLightingProxy.Devices;

/// <summary>
/// Represents where the LampArrays come from: Windows, or a simulation.
/// </summary>
/// <remarks>
/// A device that isn't opened is left to Windows. Opening it takes it over, closing the handle gives it back.
/// </remarks>
internal interface ILampArrayBackend : IAsyncDisposable
{
    /// <summary>
    /// Gets the devices that are plugged in.
    /// </summary>
    IReadOnlyList<LampArrayDescription> Devices { get; }

    /// <summary>
    /// Occurs after a device was plugged in and is in <see cref="Devices"/>. It can be raised on any thread.
    /// </summary>
    event Action<LampArrayDescription>? DeviceAdded;

    /// <summary>
    /// Occurs after a device was unplugged and is gone from <see cref="Devices"/>, with its handle. It can be raised on any thread.
    /// Handles opened for it stop working, but still have to be disposed.
    /// </summary>
    event Action<int>? DeviceRemoved;

    /// <summary>
    /// Starts to look for devices.
    /// </summary>
    void Start();

    /// <summary>
    /// Takes over the specified device.
    /// </summary>
    /// <param name="handle">The handle of the device.</param>
    /// <param name="cancellationToken">The token to cancel the open. Canceling ends it right away, a device Windows opens later is given back by the backend.</param>
    /// <returns>The opened device, or <c>null</c> if it isn't there (anymore).</returns>
    Task<ILampArrayHandle?> OpenAsync(int handle, CancellationToken cancellationToken = default);
}
