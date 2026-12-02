using System.Text.Json.Serialization;

namespace RGB.NET.DynamicLightingProxy.Protocol;

/// <summary>
/// Represents the event that the availability or the owner of a device changed.
/// </summary>
internal sealed record DeviceChangedMessage : IProxyMessage
{
    #region Constants

    /// <summary>
    /// The type of the message.
    /// </summary>
    public const string TYPE = "deviceChanged";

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
    /// Gets a value indicating whether the colors sent to the device are shown, null while nobody claims it.
    /// </summary>
    public required bool? Available { get; init; }

    /// <summary>
    /// Gets who claimed the device, null if nobody did.
    /// </summary>
    public required DeviceOwner? Owner { get; init; }

    #endregion
}
