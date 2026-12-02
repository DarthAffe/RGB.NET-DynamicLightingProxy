namespace RGB.NET.DynamicLightingProxy.Protocol;

/// <summary>
/// Represents how many levels each channel of a lamp has.
/// </summary>
internal sealed record LampLevels
{
    /// <summary>
    /// Gets the number of levels of the red channel.
    /// </summary>
    public required int Red { get; init; }

    /// <summary>
    /// Gets the number of levels of the green channel.
    /// </summary>
    public required int Green { get; init; }

    /// <summary>
    /// Gets the number of levels of the blue channel.
    /// </summary>
    public required int Blue { get; init; }

    /// <summary>
    /// Gets the number of levels of the intensity.
    /// </summary>
    public required int Intensity { get; init; }
}
