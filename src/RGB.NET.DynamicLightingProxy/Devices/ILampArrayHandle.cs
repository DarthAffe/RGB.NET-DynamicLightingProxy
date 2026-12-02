using System;

namespace RGB.NET.DynamicLightingProxy.Devices;

/// <summary>
/// Represents a LampArray the proxy took over. Disposing it gives the device back to Windows.
/// </summary>
internal interface ILampArrayHandle : IDisposable
{
    /// <summary>
    /// Gets a value indicating whether the colors written are shown. A foreground app or the settings can take the device away.
    /// </summary>
    bool IsAvailable { get; }

    /// <summary>
    /// Occurs when <see cref="IsAvailable"/> changed, with its new value. It can be raised on any thread.
    /// </summary>
    event Action<bool>? AvailabilityChanged;

    /// <summary>
    /// Sets the colors of the specified lamps.
    /// </summary>
    /// <param name="indices">The indices of the lamps.</param>
    /// <param name="rgb">Red, green and blue of each lamp, in the order of the indices.</param>
    void SetColors(ReadOnlySpan<int> indices, ReadOnlySpan<byte> rgb);
}
