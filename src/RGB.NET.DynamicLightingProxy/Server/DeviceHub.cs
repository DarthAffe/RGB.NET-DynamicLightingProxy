using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using RGB.NET.DynamicLightingProxy.Devices;
using RGB.NET.DynamicLightingProxy.Protocol;

namespace RGB.NET.DynamicLightingProxy.Server;

/// <summary>
/// Keeps the devices, who claimed them and the sessions that get their events.
/// </summary>
/// <remarks>
/// Every change and every message it causes happens under one lock, so all sessions see the events in the same order,
/// and a session that joins gets a welcome that fits the events after it.
/// Devices are only held while they are claimed. Disposing a writer (release, disconnect, unplug) gives the device back to Windows,
/// which may take a moment, so it happens outside the lock.
/// </remarks>
internal sealed class DeviceHub : IDisposable
{
    #region Properties & Fields

    private readonly ILampArrayBackend _backend;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger _logger;
    private readonly Lock _lock = new();
    private readonly Dictionary<int, DeviceState> _devices = [];
    private readonly List<ClientSession> _sessions = [];

    private bool _isDisposed;

    #endregion

    #region Constructors

    /// <summary>
    /// Initializes a new instance of the <see cref="DeviceHub"/> class.
    /// </summary>
    /// <param name="backend">Where the devices come from. It isn't disposed with the hub.</param>
    /// <param name="timeProvider">The time provider for the update intervals.</param>
    /// <param name="logger">The logger.</param>
    public DeviceHub(ILampArrayBackend backend, TimeProvider timeProvider, ILogger logger)
    {
        this._backend = backend;
        this._timeProvider = timeProvider;
        this._logger = logger;
    }

    #endregion

    #region Methods

    /// <summary>
    /// Starts to follow the devices of the backend.
    /// </summary>
    public void Start()
    {
        _backend.DeviceAdded += OnDeviceAdded;
        _backend.DeviceRemoved += OnDeviceRemoved;

        foreach (LampArrayDescription device in _backend.Devices)
            OnDeviceAdded(device);

        _backend.Start();
    }

    /// <summary>
    /// Gets what the proxy does right now.
    /// </summary>
    /// <returns>The devices and the clients.</returns>
    public ProxyStatus GetStatus()
    {
        lock (_lock)
        {
            DeviceStatus[] devices = [.. _devices.Values.OrderBy(d => d.Description.Handle)
                                                        .Select(d => new DeviceStatus(d.Description.Handle, d.Description.Name, d.Description.Kind, d.Owner?.ClientName, d.IsAvailable,
                                                                                      d.UnavailableSince is long since ? _timeProvider.GetElapsedTime(since) : null))];
            return new ProxyStatus(devices, [.. _sessions.Select(s => s.ClientName)]);
        }
    }

    /// <summary>
    /// Adds the specified session after its hello and sends it the welcome with all devices.
    /// </summary>
    /// <param name="session">The session.</param>
    /// <param name="proxyVersion">The version of the proxy for the welcome.</param>
    public void Join(ClientSession session, string proxyVersion)
    {
        lock (_lock)
        {
            if (_isDisposed) return;

            _sessions.Add(session);
            session.Send(new WelcomeMessage
            {
                Protocol = ProtocolConstants.VERSION,
                Proxy = proxyVersion,
                Devices = [.. _devices.Values.OrderBy(d => d.Description.Handle).Select(d => CreateInfo(d, session))]
            });
        }
    }

    /// <summary>
    /// Removes the specified session and releases its claims.
    /// </summary>
    /// <param name="session">The session.</param>
    public void Leave(ClientSession session)
    {
        List<LampArrayWriter> writers = [];
        lock (_lock)
        {
            if (!_sessions.Remove(session)) return;

            foreach (DeviceState device in _devices.Values.Where(d => d.Owner == session))
            {
                // a claim that is still opening notices it once the open is done
                if (TakeWriter(device) is LampArrayWriter writer)
                    writers.Add(writer);

                Log.DeviceReleased(_logger, device.Description.Handle, session.ClientName);
                SendChanged(device);
            }
        }

        foreach (LampArrayWriter writer in writers)
            writer.Dispose();
    }

    /// <summary>
    /// Claims the specified device for the specified session and answers it.
    /// </summary>
    /// <param name="session">The session.</param>
    /// <param name="handle">The handle of the device.</param>
    /// <param name="cancellationToken">The token of the session, it cancels opening the device. Unplugging the device cancels it as well.</param>
    public async Task ClaimAsync(ClientSession session, int handle, CancellationToken cancellationToken)
    {
        DeviceState? device;
        lock (_lock)
        {
            if (!_devices.TryGetValue(handle, out device))
            {
                session.Send(CreateError(ErrorCodes.UNKNOWN_DEVICE, $"There's no device {handle}.", ClaimMessage.TYPE, handle));
                return;
            }

            if (device.Owner == session)
            {
                session.Send(new ClaimedMessage { Device = handle });
                return;
            }

            if (device.Owner != null)
            {
                session.Send(CreateError(ErrorCodes.CLAIMED, $"The device is claimed by {device.Owner.ClientName}.", ClaimMessage.TYPE, handle, CreateOwner(device, session)));
                return;
            }

            device.Owner = session;
        }

        ILampArrayHandle? opened = null;
        using CancellationTokenSource opening = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, device.Unplugged.Token);
        try
        {
            opened = await _backend.OpenAsync(handle, opening.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (opening.IsCancellationRequested)
        {
            // the session ends, the proxy stops or the device is gone; Windows may answer the open of an unplugged device only seconds later
        }
        catch (Exception ex)
        {
            Log.OpenFailed(_logger, ex, handle);
        }

        lock (_lock)
        {
            // the device may be gone, or the session may have left while it opened
            bool isStillClaimed = !_isDisposed && _devices.TryGetValue(handle, out DeviceState? current) && (current == device) && (device.Owner == session);
            if ((opened == null) || !isStillClaimed)
            {
                session.Send(CreateError(ErrorCodes.UNKNOWN_DEVICE, $"The device {handle} couldn't be opened.", ClaimMessage.TYPE, handle));

                // clients that joined while it opened saw the owner in their welcome
                if (isStillClaimed)
                {
                    device.Owner = null;
                    SendChanged(device);
                }
            }
            else
            {
                LampArrayWriter writer = new(opened, device.Description.Lamps.Count, device.Description.MinUpdateInterval, _timeProvider, _logger);
                writer.AvailabilityChanged += isAvailable => OnAvailabilityChanged(device, writer, isAvailable);
                device.Writer = writer;
                SetAvailable(device, writer.IsAvailable);
                opened = null;

                Log.DeviceClaimed(_logger, handle, session.ClientName);
                session.Send(new ClaimedMessage { Device = handle });
                SendChanged(device);
            }
        }

        opened?.Dispose();
    }

    /// <summary>
    /// Releases the specified device for the specified session and answers it.
    /// </summary>
    /// <param name="session">The session.</param>
    /// <param name="handle">The handle of the device.</param>
    public void Release(ClientSession session, int handle)
    {
        LampArrayWriter? writer;
        lock (_lock)
        {
            if (!_devices.TryGetValue(handle, out DeviceState? device))
            {
                session.Send(CreateError(ErrorCodes.UNKNOWN_DEVICE, $"There's no device {handle}.", ReleaseMessage.TYPE, handle));
                return;
            }

            if (device.Owner != session)
            {
                session.Send(CreateError(ErrorCodes.NOT_CLAIMED, $"The device {handle} isn't claimed by this session.", ReleaseMessage.TYPE, handle));
                return;
            }

            writer = TakeWriter(device);
            Log.DeviceReleased(_logger, handle, session.ClientName);
            session.Send(new ReleasedMessage { Device = handle });
            SendChanged(device);
        }

        writer?.Dispose();
    }

    /// <summary>
    /// Sets the colors of the specified device. Only failures are answered.
    /// </summary>
    /// <param name="session">The session.</param>
    /// <param name="message">The colors.</param>
    /// <param name="buffer">A buffer of the session for the decoded colors, it's grown if it's too small.</param>
    public void SetColors(ClientSession session, ColorsMessage message, ref byte[] buffer)
    {
        LampArrayWriter? writer;
        lock (_lock)
        {
            if (!_devices.TryGetValue(message.Device, out DeviceState? device))
            {
                session.Send(CreateError(ErrorCodes.UNKNOWN_DEVICE, $"There's no device {message.Device}.", ColorsMessage.TYPE, message.Device));
                return;
            }

            writer = device.Owner == session ? device.Writer : null;
            if (writer == null)
            {
                session.Send(CreateError(ErrorCodes.NOT_CLAIMED, $"The device {message.Device} isn't claimed by this session.", ColorsMessage.TYPE, message.Device));
                return;
            }
        }

        int length = writer.LampCount * 3;
        if (buffer.Length < length)
            buffer = new byte[length];

        if (!HexColors.TryDecode(message.Colors, buffer.AsSpan(0, length)))
        {
            session.Send(CreateError(ErrorCodes.INVALID_COLORS, $"The device has {writer.LampCount} lamps, that's {writer.LampCount * 6} hexadecimal digits.",
                                     ColorsMessage.TYPE, message.Device));
            return;
        }

        // a writer that was released in between ignores it
        writer.Submit(buffer.AsSpan(0, length));
    }

    private void OnDeviceAdded(LampArrayDescription description)
    {
        lock (_lock)
        {
            // it may have been removed already, the events come from different threads
            if (_isDisposed || _devices.ContainsKey(description.Handle) || _backend.Devices.All(d => d.Handle != description.Handle)) return;

            DeviceState device = new(description);
            _devices.Add(description.Handle, device);

            foreach (ClientSession session in _sessions)
                session.Send(new DeviceAddedMessage(CreateInfo(device, session)));
        }
    }

    private void OnDeviceRemoved(int handle)
    {
        LampArrayWriter? writer;
        DeviceState? device;
        lock (_lock)
        {
            if (!_devices.Remove(handle, out device)) return;

            writer = TakeWriter(device);
            foreach (ClientSession session in _sessions)
                session.Send(new DeviceRemovedMessage { Device = handle });
        }

        // a claim that's still opening answers with the removal
        device.Unplugged.Cancel();
        writer?.Dispose();
    }

    private void OnAvailabilityChanged(DeviceState device, LampArrayWriter writer, bool isAvailable)
    {
        lock (_lock)
        {
            if ((device.Writer != writer) || (device.IsAvailable == isAvailable)) return;

            SetAvailable(device, isAvailable);
            Log.AvailabilityChanged(_logger, device.Description.Handle, isAvailable);
            SendChanged(device);
        }
    }

    // under the lock
    private void SetAvailable(DeviceState device, bool isAvailable)
    {
        device.IsAvailable = isAvailable;
        device.UnavailableSince = isAvailable ? null : device.UnavailableSince ?? _timeProvider.GetTimestamp();
    }

    // under the lock, the writer has to be disposed outside of it
    private static LampArrayWriter? TakeWriter(DeviceState device)
    {
        LampArrayWriter? writer = device.Writer;
        device.Writer = null;
        device.Owner = null;
        device.IsAvailable = null;
        device.UnavailableSince = null;
        return writer;
    }

    // under the lock
    private void SendChanged(DeviceState device)
    {
        foreach (ClientSession session in _sessions)
            session.Send(new DeviceChangedMessage { Device = device.Description.Handle, Available = device.IsAvailable, Owner = CreateOwner(device, session) });
    }

    private static DeviceOwner? CreateOwner(DeviceState device, ClientSession receiver)
        => device.Owner == null ? null : new DeviceOwner { Client = device.Owner.ClientName, You = device.Owner == receiver };

    private static DeviceInfo CreateInfo(DeviceState device, ClientSession receiver)
    {
        LampArrayDescription description = device.Description;
        return new DeviceInfo
        {
            Device = description.Handle,
            Id = description.Id,
            Name = description.Name,
            VendorId = description.VendorId,
            ProductId = description.ProductId,
            Version = description.Version,
            Kind = description.Kind,
            Size = description.Size,
            MinUpdateInterval = description.MinUpdateInterval.TotalMilliseconds,
            Available = device.IsAvailable,
            Owner = CreateOwner(device, receiver),
            Lamps = description.Lamps
        };
    }

    private static ErrorMessage CreateError(string code, string message, string request, int device, DeviceOwner? owner = null)
        => new() { Code = code, Message = message, Request = request, Device = device, Owner = owner };

    /// <inheritdoc />
    public void Dispose()
    {
        List<LampArrayWriter> writers = [];
        lock (_lock)
        {
            if (_isDisposed) return;

            _isDisposed = true;
            _backend.DeviceAdded -= OnDeviceAdded;
            _backend.DeviceRemoved -= OnDeviceRemoved;

            foreach (DeviceState device in _devices.Values)
                if (TakeWriter(device) is LampArrayWriter writer)
                    writers.Add(writer);

            _devices.Clear();
            _sessions.Clear();
        }

        foreach (LampArrayWriter writer in writers)
            writer.Dispose();
    }

    #endregion

    #region Types

    private sealed class DeviceState(LampArrayDescription description)
    {
        public LampArrayDescription Description { get; } = description;

        // set from the claim on, the writer only once the device is open
        public ClientSession? Owner { get; set; }

        public LampArrayWriter? Writer { get; set; }

        public bool? IsAvailable { get; set; }

        // the timestamp since a claimed device isn't available
        public long? UnavailableSince { get; set; }

        // canceled once it's unplugged, it ends an open that's still running; it has no timer, so it's not disposed
        public CancellationTokenSource Unplugged { get; } = new();
    }

    #endregion
}
