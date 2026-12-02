using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using RGB.NET.DynamicLightingProxy.Protocol;
using Windows.Devices.Enumeration;
using Windows.Devices.Lights;
using Windows.System;
using Windows.UI;
using ProtocolLampInfo = RGB.NET.DynamicLightingProxy.Protocol.LampInfo;

namespace RGB.NET.DynamicLightingProxy.Devices;

/// <summary>
/// Represents the LampArrays of Windows (Windows.Devices.Lights).
/// </summary>
/// <remarks>
/// A device is opened once when it's plugged in, to read its lamps, and released right after, so Windows keeps it until someone claims it.
/// </remarks>
internal sealed class WinRtLampArrayBackend : ILampArrayBackend
{
    #region Constants

    private const double MILLIMETERS_PER_METER = 1000;

    // it took about 4 ms, a device that isn't shown takes that long to claim
    private static readonly TimeSpan OPEN_AVAILABILITY_TIMEOUT = TimeSpan.FromMilliseconds(250);

    #endregion

    #region Properties & Fields

    private readonly ILogger _logger;
    private readonly Lock _lock = new();

    // by device id, the ones that are plugged in with the number of their read, and the ones of them that are read
    private readonly Dictionary<string, int> _present = [];
    private readonly Dictionary<string, LampArrayDescription> _described = [];

    private DeviceWatcher? _watcher;
    private int _lastHandle;
    private int _lastRead;
    private volatile LampArrayDescription[] _devices = [];

    /// <inheritdoc />
    public IReadOnlyList<LampArrayDescription> Devices => _devices;

    #endregion

    #region Events

    /// <inheritdoc />
    public event Action<LampArrayDescription>? DeviceAdded;

    /// <inheritdoc />
    public event Action<int>? DeviceRemoved;

    #endregion

    #region Constructors

    /// <summary>
    /// Initializes a new instance of the <see cref="WinRtLampArrayBackend"/> class.
    /// </summary>
    /// <param name="logger">The logger.</param>
    public WinRtLampArrayBackend(ILogger logger)
    {
        this._logger = logger;
    }

    #endregion

    #region Methods

    /// <inheritdoc />
    public void Start()
    {
        if (_watcher != null) return;

        DeviceWatcher watcher = DeviceInformation.CreateWatcher(LampArray.GetDeviceSelector());
        watcher.Added += OnAdded;
        watcher.Removed += OnRemoved;
        _watcher = watcher;
        watcher.Start();
    }

    private void OnAdded(DeviceWatcher sender, DeviceInformation info)
    {
        int read;
        lock (_lock)
        {
            if (_present.ContainsKey(info.Id)) return;

            read = ++_lastRead;
            _present.Add(info.Id, read);
        }

        _ = Task.Run(() => DescribeAsync(info.Id, info.Name, read));
    }

    private async Task DescribeAsync(string id, string name, int read)
    {
        LampArrayDescription? description;
        try
        {
            description = await ReadAsync(id, name).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Log.DescribeFailed(_logger, ex, name, id);
            return;
        }
        finally
        {
            // reading took the device, nothing holds the LampArray anymore once ReadAsync is done
            WinRtLampArrayHandle.ReleaseUnreferenced();
        }

        if (description == null)
        {
            Log.NoLampArray(_logger, name, id);
            return;
        }

        lock (_lock)
        {
            // it was unplugged while it was read, or unplugged and plugged in again, then the newer read counts
            if (!_present.TryGetValue(id, out int currentRead) || (currentRead != read)) return;

            description = description with { Handle = ++_lastHandle };
            _described[id] = description;
            _devices = [.. _described.Values.OrderBy(d => d.Handle)];
        }

        Log.DeviceAdded(_logger, description.Handle, description.Name, description.Kind, description.Lamps.Count, description.VendorId, description.ProductId, description.Id);
        DeviceAdded?.Invoke(description);
    }

    // a method of its own, so nothing references the LampArray anymore once it's done
    private static async Task<LampArrayDescription?> ReadAsync(string id, string name)
    {
        LampArray? lampArray = await LampArray.FromIdAsync(id);
        return lampArray == null ? null : Describe(lampArray, id, name);
    }

    private static LampArrayDescription Describe(LampArray lampArray, string id, string name)
    {
        int lampCount = lampArray.LampCount;

        // Windows binds keys to lamps, not lamps to keys; the first key of a lamp wins
        int[] virtualKeys = new int[lampCount];
        if (lampArray.SupportsVirtualKeys)
            for (int virtualKey = 1; virtualKey < 256; virtualKey++)
                foreach (int index in lampArray.GetIndicesForKey((VirtualKey)virtualKey))
                    if ((index >= 0) && (index < lampCount) && (virtualKeys[index] == 0))
                        virtualKeys[index] = virtualKey;

        nint layout = KeyUsages.GetDefaultLayout();
        ProtocolLampInfo[] lamps = new ProtocolLampInfo[lampCount];
        for (int i = 0; i < lampCount; i++)
        {
            Windows.Devices.Lights.LampInfo lamp = lampArray.GetLampInfo(i);
            lamps[i] = new ProtocolLampInfo
            {
                X = ToMillimeters(lamp.Position.X),
                Y = ToMillimeters(lamp.Position.Y),
                Z = ToMillimeters(lamp.Position.Z),
                Purposes = LampPurposeNames.GetNames((uint)lamp.Purposes),
                Levels = new LampLevels { Red = lamp.RedLevelCount, Green = lamp.GreenLevelCount, Blue = lamp.BlueLevelCount, Intensity = lamp.GainLevelCount },
                FixedColor = lamp.FixedColor is Color color ? HexColors.Encode(color.R, color.G, color.B) : null,
                Latency = lamp.UpdateLatency.TotalMilliseconds,
                VirtualKey = virtualKeys[i],
                Usage = virtualKeys[i] == 0 ? 0 : KeyUsages.GetUsage(virtualKeys[i], layout)
            };
        }

        return new LampArrayDescription
        {
            Handle = 0,
            Id = id,
            Name = name,
            VendorId = lampArray.HardwareVendorId,
            ProductId = lampArray.HardwareProductId,
            Version = lampArray.HardwareVersion,
            Kind = LampArrayKindNames.GetName((int)lampArray.LampArrayKind),
            Size = new DeviceSize
            {
                Width = ToMillimeters(lampArray.BoundingBox.X),
                Height = ToMillimeters(lampArray.BoundingBox.Y),
                Depth = ToMillimeters(lampArray.BoundingBox.Z)
            },
            MinUpdateInterval = lampArray.MinUpdateInterval,
            Lamps = lamps
        };
    }

    // WinRT has meters as floats, rounded to micrometers they come out as the device declared them
    private static double ToMillimeters(float meters) => Math.Round(meters * MILLIMETERS_PER_METER, 3);

    private void OnRemoved(DeviceWatcher sender, DeviceInformationUpdate update)
    {
        LampArrayDescription? removed;
        lock (_lock)
        {
            _present.Remove(update.Id);
            if (!_described.Remove(update.Id, out removed)) return;

            _devices = [.. _described.Values.OrderBy(d => d.Handle)];
        }

        Log.DeviceRemoved(_logger, removed.Handle);
        DeviceRemoved?.Invoke(removed.Handle);
    }

    /// <inheritdoc />
    public async Task<ILampArrayHandle?> OpenAsync(int handle, CancellationToken cancellationToken = default)
    {
        string? id = _devices.FirstOrDefault(d => d.Handle == handle)?.Id;
        if (id == null) return null;

        // Windows doesn't stop an open, it waits until it handed over the device, which took seconds on some devices
        Task<LampArray> opening = LampArray.FromIdAsync(id).AsTask();
        LampArray? lampArray;
        try
        {
            lampArray = await opening.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // nothing references what it opens, so it's given back once it's done
            _ = opening.ContinueWith(static _ => WinRtLampArrayHandle.ReleaseUnreferenced(), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
            throw;
        }

        if (lampArray == null) return null;

        WinRtLampArrayHandle opened = new(lampArray);
        try
        {
            // right after opening Windows reports the device as not available for a few ms, the clients shouldn't see that
            await opened.WaitUntilAvailableAsync(OPEN_AVAILABILITY_TIMEOUT, cancellationToken).ConfigureAwait(false);
            return opened;
        }
        catch
        {
            opened.Dispose();
            throw;
        }
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        DeviceWatcher? watcher = _watcher;
        _watcher = null;
        if (watcher != null)
        {
            watcher.Added -= OnAdded;
            watcher.Removed -= OnRemoved;
            if (watcher.Status is DeviceWatcherStatus.Started or DeviceWatcherStatus.EnumerationCompleted)
                watcher.Stop();
        }

        return ValueTask.CompletedTask;
    }

    #endregion
}
