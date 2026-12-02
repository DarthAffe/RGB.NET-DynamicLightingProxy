using System;
using System.Collections.Generic;
using System.Threading;

namespace RGB.NET.DynamicLightingProxy.Devices;

/// <summary>
/// Represents an opened simulated device. It keeps every write, so tests can check them.
/// </summary>
internal sealed class SimulatedLampArrayHandle : ILampArrayHandle
{
    #region Properties & Fields

    private readonly SimulatedLampArrayBackend.SimulatedDevice _device;
    private readonly Lock _lock = new();
    private readonly List<(int[] indices, byte[] rgb)> _writes = [];

    /// <summary>
    /// Gets a value indicating whether the handle is disposed, so the device is given back.
    /// </summary>
    public bool IsDisposed { get; private set; }

    /// <inheritdoc />
    public bool IsAvailable => !IsDisposed && _device.IsPlugged && _device.IsAvailable;

    /// <summary>
    /// Gets a copy of the writes so far: the indices and red, green and blue of each.
    /// </summary>
    public IReadOnlyList<(int[] indices, byte[] rgb)> Writes
    {
        get
        {
            lock (_lock)
                return [.. _writes];
        }
    }

    #endregion

    #region Events

    /// <inheritdoc />
    public event Action<bool>? AvailabilityChanged;

    #endregion

    #region Constructors

    internal SimulatedLampArrayHandle(SimulatedLampArrayBackend.SimulatedDevice device)
    {
        this._device = device;
    }

    #endregion

    #region Methods

    /// <inheritdoc />
    public void SetColors(ReadOnlySpan<int> indices, ReadOnlySpan<byte> rgb)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        if (!_device.IsPlugged) throw new InvalidOperationException("The simulated device is unplugged.");

        lock (_lock)
            _writes.Add((indices.ToArray(), rgb.ToArray()));

        _device.Show(indices, rgb);
    }

    internal void RaiseAvailabilityChanged(bool isAvailable)
    {
        if (!IsDisposed)
            AvailabilityChanged?.Invoke(isAvailable);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (IsDisposed) return;

        IsDisposed = true;
        _device.Close(this);
    }

    #endregion
}
