using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace RGB.NET.DynamicLightingProxy.Devices;

/// <summary>
/// Represents simulated LampArrays, for apps that are written without hardware (--simulate) and for the tests.
/// </summary>
/// <remarks>
/// It starts with a keyboard and a strip (<see cref="SimulatedDevices"/>). Devices can be plugged in and unplugged, and their availability changed,
/// like Windows would when a foreground app takes them.
/// </remarks>
internal sealed class SimulatedLampArrayBackend : ILampArrayBackend
{
    #region Properties & Fields

    private readonly Lock _lock = new();
    private readonly bool _addDefaultDevices;
    private readonly Dictionary<int, SimulatedDevice> _plugged = [];

    private int _lastHandle;
    private bool _isStarted;
    private volatile LampArrayDescription[] _devices = [];

    /// <inheritdoc />
    public IReadOnlyList<LampArrayDescription> Devices => _devices;

    /// <summary>
    /// Gets or sets what's awaited before a device is opened, with its handle. <c>false</c> fails the open. For the tests, opening a real device takes a moment.
    /// </summary>
    public Func<int, CancellationToken, Task<bool>>? Opening { get; set; }

    #endregion

    #region Events

    /// <inheritdoc />
    public event Action<LampArrayDescription>? DeviceAdded;

    /// <inheritdoc />
    public event Action<int>? DeviceRemoved;

    #endregion

    #region Constructors

    /// <summary>
    /// Initializes a new instance of the <see cref="SimulatedLampArrayBackend"/> class.
    /// </summary>
    /// <param name="addDefaultDevices">A value indicating whether the keyboard and the strip are plugged in on start.</param>
    public SimulatedLampArrayBackend(bool addDefaultDevices = true)
    {
        this._addDefaultDevices = addDefaultDevices;
    }

    #endregion

    #region Methods

    /// <inheritdoc />
    public void Start()
    {
        lock (_lock)
        {
            if (_isStarted) return;

            _isStarted = true;
        }

        if (_addDefaultDevices)
        {
            Plug(SimulatedDevices.CreateKeyboard());
            Plug(SimulatedDevices.CreateStrip());
        }
    }

    /// <summary>
    /// Plugs in a device. It's available until <see cref="SetAvailable"/> says otherwise.
    /// </summary>
    /// <param name="description">The device, its handle is replaced by a new one.</param>
    /// <returns>The device with its handle.</returns>
    public LampArrayDescription Plug(LampArrayDescription description)
    {
        lock (_lock)
        {
            description = description with { Handle = ++_lastHandle };
            _plugged[description.Handle] = new SimulatedDevice(description);
            _devices = [.. _plugged.Values.Select(d => d.Description).OrderBy(d => d.Handle)];
        }

        DeviceAdded?.Invoke(description);
        return description;
    }

    /// <summary>
    /// Unplugs the specified device. Its handles fail to write from now on.
    /// </summary>
    /// <param name="handle">The handle of the device.</param>
    public void Unplug(int handle)
    {
        lock (_lock)
        {
            if (!_plugged.Remove(handle, out SimulatedDevice? device)) return;

            device.IsPlugged = false;
            _devices = [.. _plugged.Values.Select(d => d.Description).OrderBy(d => d.Handle)];
        }

        DeviceRemoved?.Invoke(handle);
    }

    /// <summary>
    /// Sets whether the specified device shows what's written to it, like a foreground app taking it would.
    /// </summary>
    /// <param name="handle">The handle of the device.</param>
    /// <param name="isAvailable">A value indicating whether it shows what's written.</param>
    public void SetAvailable(int handle, bool isAvailable)
    {
        SimulatedDevice? device;
        lock (_lock)
            if (!_plugged.TryGetValue(handle, out device))
                return;

        foreach (SimulatedLampArrayHandle opened in device.SetAvailable(isAvailable))
            opened.RaiseAvailabilityChanged(isAvailable);
    }

    /// <summary>
    /// Gets what the specified device shows: red, green and blue of every lamp.
    /// </summary>
    /// <param name="handle">The handle of the device.</param>
    /// <returns>A copy of the colors, or <c>null</c> if the device isn't plugged in.</returns>
    public byte[]? GetColors(int handle)
    {
        lock (_lock)
            return _plugged.TryGetValue(handle, out SimulatedDevice? device) ? device.GetColors() : null;
    }

    /// <summary>
    /// Gets the handles that are open for the specified device.
    /// </summary>
    /// <param name="handle">The handle of the device.</param>
    /// <returns>The open handles.</returns>
    public IReadOnlyList<SimulatedLampArrayHandle> GetOpenHandles(int handle)
    {
        lock (_lock)
            return _plugged.TryGetValue(handle, out SimulatedDevice? device) ? device.GetHandles() : [];
    }

    /// <inheritdoc />
    public async Task<ILampArrayHandle?> OpenAsync(int handle, CancellationToken cancellationToken = default)
    {
        if ((Opening is { } opening) && !await opening(handle, cancellationToken).ConfigureAwait(false))
            return null;

        SimulatedDevice? device;
        lock (_lock)
            if (!_plugged.TryGetValue(handle, out device))
                return null;

        return device.Open();
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    #endregion

    #region Types

    internal sealed class SimulatedDevice(LampArrayDescription description)
    {
        private readonly Lock _lock = new();
        private readonly byte[] _colors = new byte[description.Lamps.Count * 3];
        private readonly List<SimulatedLampArrayHandle> _handles = [];

        public LampArrayDescription Description { get; } = description;

        public volatile bool IsPlugged = true;
        public volatile bool IsAvailable = true;

        public SimulatedLampArrayHandle Open()
        {
            SimulatedLampArrayHandle handle = new(this);
            lock (_lock)
                _handles.Add(handle);

            return handle;
        }

        public void Close(SimulatedLampArrayHandle handle)
        {
            lock (_lock)
                _handles.Remove(handle);
        }

        public SimulatedLampArrayHandle[] SetAvailable(bool isAvailable)
        {
            lock (_lock)
            {
                if (IsAvailable == isAvailable) return [];

                IsAvailable = isAvailable;
                return [.. _handles];
            }
        }

        public SimulatedLampArrayHandle[] GetHandles()
        {
            lock (_lock)
                return [.. _handles];
        }

        public void Show(ReadOnlySpan<int> indices, ReadOnlySpan<byte> rgb)
        {
            lock (_lock)
            {
                // like Windows, nothing is shown while the device isn't available
                if (!IsAvailable) return;

                for (int i = 0; i < indices.Length; i++)
                    rgb.Slice(i * 3, 3).CopyTo(_colors.AsSpan(indices[i] * 3));
            }
        }

        public byte[] GetColors()
        {
            lock (_lock)
                return [.. _colors];
        }
    }

    #endregion
}
