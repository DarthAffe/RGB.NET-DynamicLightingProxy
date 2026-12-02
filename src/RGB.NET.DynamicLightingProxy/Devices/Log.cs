using System;
using Microsoft.Extensions.Logging;

namespace RGB.NET.DynamicLightingProxy.Devices;

/// <summary>
/// The log messages of the devices.
/// </summary>
internal static partial class Log
{
    #region Methods

    [LoggerMessage(EventId = 100, Level = LogLevel.Information, Message = "Device {Handle} added: {Name} ({Kind}, {LampCount} lamps, {VendorId:X4}:{ProductId:X4}), {Id}")]
    public static partial void DeviceAdded(ILogger logger, int handle, string name, string kind, int lampCount, int vendorId, int productId, string id);

    [LoggerMessage(EventId = 101, Level = LogLevel.Information, Message = "Device {Handle} removed.")]
    public static partial void DeviceRemoved(ILogger logger, int handle);

    [LoggerMessage(EventId = 102, Level = LogLevel.Warning, Message = "Reading the device {Name} failed, it's left out: {Id}")]
    public static partial void DescribeFailed(ILogger logger, Exception exception, string name, string id);

    [LoggerMessage(EventId = 103, Level = LogLevel.Warning, Message = "Windows doesn't give a LampArray for the device {Name}, it's left out: {Id}")]
    public static partial void NoLampArray(ILogger logger, string name, string id);

    [LoggerMessage(EventId = 104, Level = LogLevel.Warning, Message = "Writing to a device failed.")]
    public static partial void WriteFailed(ILogger logger, Exception exception);

    #endregion
}
