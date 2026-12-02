namespace RGB.NET.DynamicLightingProxy.Protocol;

/// <summary>
/// Represents the bounding box of a device in millimeters.
/// </summary>
internal sealed record DeviceSize
{
    /// <summary>
    /// Gets the width in millimeters.
    /// </summary>
    public required double Width { get; init; }

    /// <summary>
    /// Gets the height in millimeters.
    /// </summary>
    public required double Height { get; init; }

    /// <summary>
    /// Gets the depth in millimeters.
    /// </summary>
    public required double Depth { get; init; }
}
