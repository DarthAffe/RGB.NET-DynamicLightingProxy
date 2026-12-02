using System;

namespace RGB.NET.DynamicLightingProxy.Protocol;

/// <summary>
/// Represents a message a client sent that breaks the protocol. It's answered with an <see cref="ErrorMessage"/>.
/// </summary>
internal sealed class ProtocolException : Exception
{
    #region Properties & Fields

    /// <summary>
    /// Gets the error code, one of <see cref="ErrorCodes"/>.
    /// </summary>
    public string Code { get; }

    /// <summary>
    /// Gets the type of the message that failed, if it's known.
    /// </summary>
    public string? Request { get; }

    #endregion

    #region Constructors

    /// <summary>
    /// Initializes a new instance of the <see cref="ProtocolException"/> class.
    /// </summary>
    /// <param name="code">The error code, one of <see cref="ErrorCodes"/>.</param>
    /// <param name="message">The text for people.</param>
    /// <param name="request">The type of the message that failed, if it's known.</param>
    /// <param name="innerException">The exception that caused it.</param>
    public ProtocolException(string code, string message, string? request = null, Exception? innerException = null)
        : base(message, innerException)
    {
        this.Code = code;
        this.Request = request;
    }

    #endregion
}
