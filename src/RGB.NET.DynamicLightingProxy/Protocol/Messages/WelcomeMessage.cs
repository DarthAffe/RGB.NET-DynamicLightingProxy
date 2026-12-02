using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace RGB.NET.DynamicLightingProxy.Protocol;

/// <summary>
/// Represents the reply to <see cref="HelloMessage"/>.
/// </summary>
internal sealed record WelcomeMessage : IProxyMessage
{
    #region Constants

    /// <summary>
    /// The type of the message.
    /// </summary>
    public const string TYPE = "welcome";

    #endregion

    #region Properties & Fields

    /// <inheritdoc />
    [JsonPropertyOrder(-1)]
    public string Type => TYPE;

    /// <summary>
    /// Gets the major version of the protocol both sides speak.
    /// </summary>
    public required int Protocol { get; init; }

    /// <summary>
    /// Gets the version of the proxy.
    /// </summary>
    public required string Proxy { get; init; }

    /// <summary>
    /// Gets all devices.
    /// </summary>
    public required IReadOnlyList<DeviceInfo> Devices { get; init; }

    #endregion
}
