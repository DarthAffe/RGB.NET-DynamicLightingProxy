using System.Text.Json.Serialization;

namespace RGB.NET.DynamicLightingProxy.Protocol;

/// <summary>
/// Represents the reply to <see cref="ClaimMessage"/>.
/// </summary>
internal sealed record ClaimedMessage : IProxyMessage
{
    #region Constants

    /// <summary>
    /// The type of the message.
    /// </summary>
    public const string TYPE = "claimed";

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
