namespace RGB.NET.DynamicLightingProxy.Protocol;

/// <summary>
/// Contains the codes of the <see cref="ErrorMessage"/>, see PROTOCOL.md.
/// </summary>
internal static class ErrorCodes
{
    #region Constants

    /// <summary>
    /// The first message wasn't hello. The connection is closed.
    /// </summary>
    public const string HELLO_REQUIRED = "helloRequired";

    /// <summary>
    /// The proxy doesn't speak the version from hello. The connection is closed.
    /// </summary>
    public const string UNSUPPORTED_PROTOCOL = "unsupportedProtocol";

    /// <summary>
    /// A line was longer than <see cref="ProtocolConstants.MAX_LINE_LENGTH"/>. The connection is closed.
    /// </summary>
    public const string MESSAGE_TOO_LONG = "messageTooLong";

    /// <summary>
    /// A line isn't a JSON object, has no type, or a field is missing or has the wrong type.
    /// </summary>
    public const string INVALID_MESSAGE = "invalidMessage";

    /// <summary>
    /// There's no device with the handle (anymore).
    /// </summary>
    public const string UNKNOWN_DEVICE = "unknownDevice";

    /// <summary>
    /// Another client owns the device.
    /// </summary>
    public const string CLAIMED = "claimed";

    /// <summary>
    /// colors or release for a device the client doesn't own.
    /// </summary>
    public const string NOT_CLAIMED = "notClaimed";

    /// <summary>
    /// The colors aren't hexadecimal or have the wrong length.
    /// </summary>
    public const string INVALID_COLORS = "invalidColors";

    /// <summary>
    /// All codes, for the tests against the documentation.
    /// </summary>
    public static readonly string[] ALL = [HELLO_REQUIRED, UNSUPPORTED_PROTOCOL, MESSAGE_TOO_LONG, INVALID_MESSAGE, UNKNOWN_DEVICE, CLAIMED, NOT_CLAIMED, INVALID_COLORS];

    #endregion
}
