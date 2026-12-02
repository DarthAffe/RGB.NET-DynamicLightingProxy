using System.Text.Json.Serialization;

namespace RGB.NET.DynamicLightingProxy.Protocol;

/// <summary>
/// Represents the colors a client sets on all lamps of a device.
/// </summary>
internal sealed record ColorsMessage : IClientMessage
{
    #region Constants

    /// <summary>
    /// The type of the message.
    /// </summary>
    public const string TYPE = "colors";

    #endregion

    #region Properties & Fields

    /// <inheritdoc />
    [JsonPropertyOrder(-1)]
    public string Type => TYPE;

    /// <summary>
    /// Gets the handle of the device.
    /// </summary>
    public required int Device { get; init; }

    /// <summary>
    /// Gets the colors, RRGGBB for every lamp in lamp index order.
    /// </summary>
    public required string Colors { get; init; }

    #endregion
}
