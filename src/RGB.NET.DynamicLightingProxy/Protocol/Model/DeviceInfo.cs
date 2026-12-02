using System.Collections.Generic;

namespace RGB.NET.DynamicLightingProxy.Protocol;

/// <summary>
/// Represents a device as the protocol describes it, one LampArray.
/// </summary>
/// <remarks>
/// It isn't sealed, since <see cref="DeviceAddedMessage"/> carries all of its fields.
/// </remarks>
internal record DeviceInfo
{
    /// <summary>
    /// Gets the handle of the device, unique while the proxy runs.
    /// </summary>
    public required int Device { get; init; }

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
    /// Gets the shortest time between two frames in milliseconds.
    /// </summary>
    public required double MinUpdateInterval { get; init; }

    /// <summary>
    /// Gets a value indicating whether the colors sent to the device are shown, null while nobody claims it.
    /// </summary>
    public required bool? Available { get; init; }

    /// <summary>
    /// Gets who claimed the device, null if nobody did.
    /// </summary>
    public required DeviceOwner? Owner { get; init; }

    /// <summary>
    /// Gets the lamps in index order.
    /// </summary>
    public required IReadOnlyList<LampInfo> Lamps { get; init; }
}
