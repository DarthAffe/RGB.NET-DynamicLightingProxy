namespace RGB.NET.DynamicLightingProxy.Protocol;

/// <summary>
/// Contains the constants of the protocol, see PROTOCOL.md.
/// </summary>
internal static class ProtocolConstants
{
    #region Constants

    /// <summary>
    /// The name of the pipe the proxy listens on.
    /// </summary>
    public const string PIPE_NAME = "RGB.NET.DynamicLightingProxy";

    /// <summary>
    /// The major version of the protocol the proxy speaks.
    /// </summary>
    public const int VERSION = 1;

    /// <summary>
    /// The maximum length of a message in bytes, without its line break.
    /// </summary>
    public const int MAX_LINE_LENGTH = 1024 * 1024;

    /// <summary>
    /// The maximum length of the name of a client, longer names are shortened.
    /// </summary>
    public const int MAX_CLIENT_NAME_LENGTH = 64;

    #endregion
}
