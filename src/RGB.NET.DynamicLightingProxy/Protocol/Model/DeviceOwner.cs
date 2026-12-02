namespace RGB.NET.DynamicLightingProxy.Protocol;

/// <summary>
/// Represents who claimed a device.
/// </summary>
internal sealed record DeviceOwner
{
    /// <summary>
    /// Gets the name the owner sent with its hello.
    /// </summary>
    public required string Client { get; init; }

    /// <summary>
    /// Gets a value indicating whether the owner is the session that receives the message.
    /// </summary>
    public required bool You { get; init; }
}
