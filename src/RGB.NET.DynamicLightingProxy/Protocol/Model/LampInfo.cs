using System.Collections.Generic;

namespace RGB.NET.DynamicLightingProxy.Protocol;

/// <summary>
/// Represents a lamp of a device.
/// </summary>
internal sealed record LampInfo
{
    /// <summary>
    /// Gets the x-position from the top left front corner of the bounding box in millimeters.
    /// </summary>
    public required double X { get; init; }

    /// <summary>
    /// Gets the y-position from the top left front corner of the bounding box in millimeters.
    /// </summary>
    public required double Y { get; init; }

    /// <summary>
    /// Gets the z-position from the top left front corner of the bounding box in millimeters.
    /// </summary>
    public required double Z { get; init; }

    /// <summary>
    /// Gets what the lamp is for, see <see cref="LampPurposeNames"/>.
    /// </summary>
    public required IReadOnlyList<string> Purposes { get; init; }

    /// <summary>
    /// Gets how many levels each channel has.
    /// </summary>
    public required LampLevels Levels { get; init; }

    /// <summary>
    /// Gets the color (RRGGBB) of a lamp that can only be dimmed, null for a lamp that can show any color.
    /// </summary>
    public required string? FixedColor { get; init; }

    /// <summary>
    /// Gets how long the lamp takes to show a new color in milliseconds.
    /// </summary>
    public required double Latency { get; init; }

    /// <summary>
    /// Gets the Windows virtual key of the key the lamp is under, 0 for none.
    /// </summary>
    public required int VirtualKey { get; init; }

    /// <summary>
    /// Gets the HID keyboard usage (page 0x07) of the key the lamp is under, 0 for none.
    /// </summary>
    public required int Usage { get; init; }
}
