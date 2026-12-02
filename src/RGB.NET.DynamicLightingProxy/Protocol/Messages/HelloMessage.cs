using System.Text.Json.Serialization;

namespace RGB.NET.DynamicLightingProxy.Protocol;

/// <summary>
/// Represents the first message of a client.
/// </summary>
internal sealed record HelloMessage : IClientMessage
{
    #region Constants

    /// <summary>
    /// The type of the message.
    /// </summary>
    public const string TYPE = "hello";

    #endregion

    #region Properties & Fields

    /// <inheritdoc />
    [JsonPropertyOrder(-1)]
    public string Type => TYPE;

    /// <summary>
    /// Gets the major version of the protocol the client speaks.
    /// </summary>
    public required int Protocol { get; init; }

    /// <summary>
    /// Gets the name of the client, shown to the user and to other clients.
    /// </summary>
    public required string Client { get; init; }

    #endregion
}
