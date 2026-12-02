using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace RGB.NET.DynamicLightingProxy.Protocol;

/// <summary>
/// Represents an error, see <see cref="ErrorCodes"/>.
/// </summary>
internal sealed record ErrorMessage : IProxyMessage
{
    #region Constants

    /// <summary>
    /// The type of the message.
    /// </summary>
    public const string TYPE = "error";

    #endregion

    #region Properties & Fields

    /// <inheritdoc />
    [JsonPropertyOrder(-1)]
    public string Type => TYPE;

    /// <summary>
    /// Gets the error code, one of <see cref="ErrorCodes"/>.
    /// </summary>
    public required string Code { get; init; }

    /// <summary>
    /// Gets the text for people.
    /// </summary>
    public required string Message { get; init; }

    /// <summary>
    /// Gets the type of the message that failed, if it's known.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Request { get; init; }

    /// <summary>
    /// Gets the handle of the device the error is about, if any.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Device { get; init; }

    /// <summary>
    /// Gets the owner of the device for <see cref="ErrorCodes.CLAIMED"/>.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DeviceOwner? Owner { get; init; }

    /// <summary>
    /// Gets the protocol versions the proxy speaks for <see cref="ErrorCodes.UNSUPPORTED_PROTOCOL"/>.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<int>? Supported { get; init; }

    #endregion
}
