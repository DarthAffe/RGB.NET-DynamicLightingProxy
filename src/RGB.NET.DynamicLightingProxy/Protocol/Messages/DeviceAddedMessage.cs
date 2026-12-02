using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;

namespace RGB.NET.DynamicLightingProxy.Protocol;

/// <summary>
/// Represents the event that a device was plugged in. It carries all fields of the device.
/// </summary>
internal sealed record DeviceAddedMessage : DeviceInfo, IProxyMessage
{
    #region Constants

    /// <summary>
    /// The type of the message.
    /// </summary>
    public const string TYPE = "deviceAdded";

    #endregion

    #region Properties & Fields

    /// <inheritdoc />
    [JsonPropertyOrder(-1)]
    public string Type => TYPE;

    #endregion

    #region Constructors

    /// <summary>
    /// Initializes a new instance of the <see cref="DeviceAddedMessage"/> class.
    /// </summary>
    public DeviceAddedMessage()
    { }

    /// <summary>
    /// Initializes a new instance of the <see cref="DeviceAddedMessage"/> class with the fields of the specified device.
    /// </summary>
    /// <param name="device">The device that was plugged in.</param>
    [SetsRequiredMembers]
    public DeviceAddedMessage(DeviceInfo device)
        : base(device)
    { }

    #endregion
}
