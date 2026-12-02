namespace RGB.NET.DynamicLightingProxy.Protocol;

/// <summary>
/// Represents a message of the protocol, one line of JSON.
/// </summary>
internal interface IMessage
{
    /// <summary>
    /// Gets the type of the message, its "type" field.
    /// </summary>
    string Type { get; }
}

/// <summary>
/// Represents a message a client sends to the proxy.
/// </summary>
internal interface IClientMessage : IMessage;

/// <summary>
/// Represents a message the proxy sends to a client.
/// </summary>
internal interface IProxyMessage : IMessage;
