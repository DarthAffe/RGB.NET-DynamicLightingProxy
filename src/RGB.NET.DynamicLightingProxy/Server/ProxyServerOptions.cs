using System;
using RGB.NET.DynamicLightingProxy.Protocol;

namespace RGB.NET.DynamicLightingProxy.Server;

/// <summary>
/// Represents the settings of the <see cref="ProxyServer"/>.
/// </summary>
internal sealed record ProxyServerOptions
{
    /// <summary>
    /// Gets the name of the pipe, without \\.\pipe\.
    /// </summary>
    public string PipeName { get; init; } = ProtocolConstants.PIPE_NAME;

    /// <summary>
    /// Gets the version of the proxy the welcome tells.
    /// </summary>
    public string ProxyVersion { get; init; } = "0.0.0";

    /// <summary>
    /// Gets the number of messages that may wait for a client before it's disconnected for not reading them.
    /// </summary>
    public int QueueCapacity { get; init; } = 1024;

    /// <summary>
    /// Gets the time provider for the update intervals of the devices.
    /// </summary>
    public TimeProvider TimeProvider { get; init; } = TimeProvider.System;
}
