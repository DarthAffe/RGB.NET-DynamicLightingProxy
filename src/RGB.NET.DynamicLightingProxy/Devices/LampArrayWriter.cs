using System;
using System.Threading;
using Microsoft.Extensions.Logging;

namespace RGB.NET.DynamicLightingProxy.Devices;

/// <summary>
/// Writes the frames of the owner of a device to it.
/// </summary>
/// <remarks>
/// A device gets at most one frame per minimum update interval. Frames that come faster replace each other, only the newest is written.
/// Only lamps that changed since the last frame are written. Once the device becomes available again, the whole last frame is written,
/// since it may show what a foreground app set in between.
/// The writer owns the handle, disposing it gives the device back to Windows.
/// </remarks>
internal sealed class LampArrayWriter : IDisposable
{
    #region Properties & Fields

    private readonly ILampArrayHandle _handle;
    private readonly TimeSpan _minUpdateInterval;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger _logger;
    private readonly ITimer _timer;
    private readonly Lock _lock = new();

    private readonly byte[] _pending;
    private readonly byte[] _shown;
    private readonly int[] _indices;
    private readonly byte[] _colors;

    private bool _hasFrame;
    private bool _isShownKnown;
    private bool _isDirty;
    private bool _isScheduled;
    private bool _hasWritten;
    private bool _isDisposed;
    private long _lastWrite;

    /// <summary>
    /// Gets the number of lamps of the device.
    /// </summary>
    public int LampCount { get; }

    /// <summary>
    /// Gets a value indicating whether the colors written are shown.
    /// </summary>
    public bool IsAvailable => _handle.IsAvailable;

    #endregion

    #region Events

    /// <summary>
    /// Occurs when <see cref="IsAvailable"/> changed, after the writer reacted to it.
    /// </summary>
    public event Action<bool>? AvailabilityChanged;

    #endregion

    #region Constructors

    /// <summary>
    /// Initializes a new instance of the <see cref="LampArrayWriter"/> class.
    /// </summary>
    /// <param name="handle">The opened device. It's disposed with the writer.</param>
    /// <param name="lampCount">The number of lamps of the device.</param>
    /// <param name="minUpdateInterval">The shortest time between two frames.</param>
    /// <param name="timeProvider">The time provider for the interval.</param>
    /// <param name="logger">The logger for failed writes.</param>
    public LampArrayWriter(ILampArrayHandle handle, int lampCount, TimeSpan minUpdateInterval, TimeProvider timeProvider, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(handle);
        ArgumentOutOfRangeException.ThrowIfNegative(lampCount);

        this._handle = handle;
        this.LampCount = lampCount;
        this._minUpdateInterval = minUpdateInterval;
        this._timeProvider = timeProvider;
        this._logger = logger;

        _pending = new byte[lampCount * 3];
        _shown = new byte[lampCount * 3];
        _indices = new int[lampCount];
        _colors = new byte[lampCount * 3];

        _timer = timeProvider.CreateTimer(_ => OnTimer(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        handle.AvailabilityChanged += OnAvailabilityChanged;
    }

    #endregion

    #region Methods

    /// <summary>
    /// Sets the colors of all lamps. They are written right away, or once the minimum update interval has passed.
    /// </summary>
    /// <param name="rgb">Red, green and blue of every lamp in index order.</param>
    /// <exception cref="ArgumentException">The colors don't fit the lamps.</exception>
    public void Submit(ReadOnlySpan<byte> rgb)
    {
        if (rgb.Length != _pending.Length) throw new ArgumentException($"The device has {LampCount} lamps, not {rgb.Length / 3.0}.", nameof(rgb));

        lock (_lock)
        {
            if (_isDisposed) return;

            rgb.CopyTo(_pending);
            _hasFrame = true;
            _isDirty = true;
            WriteOrSchedule();
        }
    }

    // under the lock
    private void WriteOrSchedule()
    {
        if (!_isDirty || _isScheduled) return;

        TimeSpan wait = _hasWritten ? _minUpdateInterval - _timeProvider.GetElapsedTime(_lastWrite) : TimeSpan.Zero;
        if (wait <= TimeSpan.Zero)
            Write();
        else
        {
            _isScheduled = true;
            _timer.Change(wait, Timeout.InfiniteTimeSpan);
        }
    }

    private void OnTimer()
    {
        lock (_lock)
        {
            _isScheduled = false;
            if (_isDisposed || !_isDirty) return;

            Write();
        }
    }

    // under the lock
    private void Write()
    {
        int count = 0;
        for (int i = 0; i < LampCount; i++)
        {
            int offset = i * 3;
            ReadOnlySpan<byte> color = _pending.AsSpan(offset, 3);
            if (_isShownKnown && color.SequenceEqual(_shown.AsSpan(offset, 3))) continue;

            _indices[count] = i;
            color.CopyTo(_colors.AsSpan(count * 3));
            count++;
        }

        _pending.CopyTo(_shown);
        _isShownKnown = true;
        _isDirty = false;

        // a frame without changes doesn't count against the interval
        if (count == 0) return;

        _lastWrite = _timeProvider.GetTimestamp();
        _hasWritten = true;

        try
        {
            _handle.SetColors(_indices.AsSpan(0, count), _colors.AsSpan(0, count * 3));
        }
        catch (Exception ex)
        {
            // the device is probably gone, if not, the next frame is written whole
            _isShownKnown = false;
            Log.WriteFailed(_logger, ex);
        }
    }

    private void OnAvailabilityChanged(bool isAvailable)
    {
        lock (_lock)
        {
            if (_isDisposed) return;

            if (isAvailable)
            {
                _isShownKnown = false;
                if (_hasFrame)
                {
                    _isDirty = true;
                    WriteOrSchedule();
                }
            }
        }

        AvailabilityChanged?.Invoke(isAvailable);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_lock)
        {
            if (_isDisposed) return;

            _isDisposed = true;
        }

        _handle.AvailabilityChanged -= OnAvailabilityChanged;
        _timer.Dispose();
        _handle.Dispose();
    }

    #endregion
}
