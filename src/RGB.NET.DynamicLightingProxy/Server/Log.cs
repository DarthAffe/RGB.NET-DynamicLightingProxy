using System;
using Microsoft.Extensions.Logging;

namespace RGB.NET.DynamicLightingProxy.Server;

/// <summary>
/// The log messages of the server and of the start.
/// </summary>
internal static partial class Log
{
    #region Methods

    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "RGB.NET Dynamic Lighting Proxy {Version} starts{Simulation} (packaged: {IsPackaged}).")]
    public static partial void Starting(ILogger logger, string version, string simulation, bool isPackaged);

    [LoggerMessage(EventId = 3, Level = LogLevel.Information, Message = "RGB.NET Dynamic Lighting Proxy stopped.")]
    public static partial void Stopped(ILogger logger);

    [LoggerMessage(EventId = 2, Level = LogLevel.Error, Message = "The pipe {PipeName} is taken, another proxy runs already. It may be the one of another signed-in user, only one user at a time can run the proxy.")]
    public static partial void PipeTaken(ILogger logger, Exception exception, string pipeName);

    [LoggerMessage(EventId = 200, Level = LogLevel.Information, Message = "Listening on the pipe {PipeName}.")]
    public static partial void Listening(ILogger logger, string pipeName);

    [LoggerMessage(EventId = 201, Level = LogLevel.Error, Message = "Accepting a client on the pipe failed.")]
    public static partial void AcceptFailed(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 202, Level = LogLevel.Information, Message = "Session {Session}: '{Client}' connected (protocol {Protocol}).")]
    public static partial void ClientJoined(ILogger logger, int session, string client, int protocol);

    [LoggerMessage(EventId = 203, Level = LogLevel.Information, Message = "Session {Session} ended.")]
    public static partial void SessionEnded(ILogger logger, int session);

    [LoggerMessage(EventId = 204, Level = LogLevel.Warning, Message = "Session {Session} is disconnected, it doesn't read what the proxy sends.")]
    public static partial void ClientTooSlow(ILogger logger, int session);

    [LoggerMessage(EventId = 205, Level = LogLevel.Warning, Message = "Session {Session} sent an invalid message ({Code}): {Message}")]
    public static partial void InvalidMessage(ILogger logger, int session, string code, string message);

    [LoggerMessage(EventId = 206, Level = LogLevel.Warning, Message = "Session {Session} failed.")]
    public static partial void SessionFailed(ILogger logger, Exception exception, int session);

    [LoggerMessage(EventId = 207, Level = LogLevel.Information, Message = "Device {Device} claimed by '{Client}'.")]
    public static partial void DeviceClaimed(ILogger logger, int device, string client);

    [LoggerMessage(EventId = 208, Level = LogLevel.Information, Message = "Device {Device} released by '{Client}'.")]
    public static partial void DeviceReleased(ILogger logger, int device, string client);

    [LoggerMessage(EventId = 209, Level = LogLevel.Warning, Message = "Opening device {Device} failed.")]
    public static partial void OpenFailed(ILogger logger, Exception exception, int device);

    [LoggerMessage(EventId = 210, Level = LogLevel.Information, Message = "Device {Device} is available: {IsAvailable}.")]
    public static partial void AvailabilityChanged(ILogger logger, int device, bool isAvailable);

    #endregion
}
