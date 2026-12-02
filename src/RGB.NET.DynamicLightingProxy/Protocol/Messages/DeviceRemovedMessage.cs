using System.Text.Json.Serialization;

namespace RGB.NET.DynamicLightingProxy.Protocol;

/// <summary>
/// Represents the event that a device was unplugged.
/// </summary>
internal sealed record DeviceRemovedMessage : IProxyMessage
{
    #region Constants

    /// <summary>
    /// The type of the message.
    /// </summary>
    public const string TYPE = "deviceRemoved";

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
