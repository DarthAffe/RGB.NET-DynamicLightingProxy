using System;
using System.Collections.Generic;
using RGB.NET.DynamicLightingProxy.Protocol;

namespace RGB.NET.DynamicLightingProxy.Devices;

/// <summary>
/// Represents what's known about a LampArray once it's plugged in. It doesn't change while it stays plugged in.
/// </summary>
internal sealed record LampArrayDescription
{
    /// <summary>
    /// Gets the handle of the device, unique while the proxy runs.
    /// </summary>
    public required int Handle { get; init; }

    /// <summary>
    /// Gets the Windows device interface id.
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// Gets the name Windows shows.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the USB/HID vendor id.
    /// </summary>
    public required int VendorId { get; init; }

    /// <summary>
    /// Gets the USB/HID product id.
    /// </summary>
    public required int ProductId { get; init; }

    /// <summary>
    /// Gets the hardware version.
    /// </summary>
    public required int Version { get; init; }

    /// <summary>
    /// Gets the kind of the device, see <see cref="LampArrayKindNames"/>.
    /// </summary>
    public required string Kind { get; init; }

    /// <summary>
    /// Gets the bounding box of the device.
    /// </summary>
    public required DeviceSize Size { get; init; }

    /// <summary>
    /// Gets the shortest time between two frames.
    /// </summary>
    public required TimeSpan MinUpdateInterval { get; init; }

    /// <summary>
    /// Gets the lamps in index order, as the protocol describes them.
    /// </summary>
    public required IReadOnlyList<LampInfo> Lamps { get; init; }
}
