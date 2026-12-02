using System.Text.Json.Serialization;

namespace RGB.NET.DynamicLightingProxy.Protocol;

/// <summary>
/// Represents the request of a client to release a device it claimed.
/// </summary>
internal sealed record ReleaseMessage : IClientMessage
{
    #region Constants

    /// <summary>
    /// The type of the message.
    /// </summary>
    public const string TYPE = "release";

    #endregion

    #region Properties & Fields

    /// <inheritdoc />
    [JsonPropertyOrder(-1)]
    public string Type => TYPE;

    /// <summary>
    /// Gets the handle of the device.
    /// </summary>
    public required int Device { get; init; }

    #endregion
}
