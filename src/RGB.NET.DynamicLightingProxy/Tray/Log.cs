using System;
using Microsoft.Extensions.Logging;

namespace RGB.NET.DynamicLightingProxy.Tray;

/// <summary>
/// The log messages of the tray icon.
/// </summary>
internal static partial class Log
{
    #region Methods

    [LoggerMessage(EventId = 300, Level = LogLevel.Warning, Message = "The tray icon couldn't be added.")]
    public static partial void TrayIconNotAdded(ILogger logger);

    [LoggerMessage(EventId = 301, Level = LogLevel.Warning, Message = "Opening {Target} failed.")]
    public static partial void OpenFailed(ILogger logger, Exception exception, string target);

    [LoggerMessage(EventId = 302, Level = LogLevel.Error, Message = "The tray icon failed to handle a message.")]
    public static partial void TrayFailed(ILogger logger, Exception exception);

    #endregion
}
