using System;
using System.Collections.Generic;

namespace RGB.NET.DynamicLightingProxy.Server;

/// <summary>
/// Represents what the proxy does right now, for the tray.
/// </summary>
/// <param name="Devices">The devices in the order of their handles.</param>
/// <param name="Clients">The names of the connected clients.</param>
internal sealed record ProxyStatus(IReadOnlyList<DeviceStatus> Devices, IReadOnlyList<string> Clients);

/// <summary>
/// Represents the state of a device.
/// </summary>
/// <param name="Handle">The handle of the device.</param>
/// <param name="Name">The name Windows shows.</param>
/// <param name="Kind">The kind of the device.</param>
/// <param name="Owner">The name of the client that claimed it, null if nobody did.</param>
/// <param name="IsAvailable">Whether the colors are shown, null while nobody claims it.</param>
/// <param name="UnavailableFor">How long a claimed device hasn't been available, null if it is or nobody claims it.</param>
internal sealed record DeviceStatus(int Handle, string Name, string Kind, string? Owner, bool? IsAvailable, TimeSpan? UnavailableFor);
