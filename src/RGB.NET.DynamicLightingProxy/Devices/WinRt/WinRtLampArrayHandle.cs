using System;
using System.Threading;
using System.Threading.Tasks;
using Windows.Devices.Lights;
using Windows.UI;

namespace RGB.NET.DynamicLightingProxy.Devices;

/// <summary>
/// Represents a LampArray of Windows the proxy holds.
/// </summary>
internal sealed class WinRtLampArrayHandle : ILampArrayHandle
{
    #region Constants

    private static readonly TimeSpan SECOND_COLLECTION_DELAY = TimeSpan.FromMilliseconds(250);

    #endregion

    #region Properties & Fields

    private volatile LampArray? _lampArray;

    /// <inheritdoc />
    public bool IsAvailable => _lampArray?.IsAvailable ?? false;

    #endregion

    #region Events

    /// <inheritdoc />
    public event Action<bool>? AvailabilityChanged;

    #endregion

    #region Constructors

    /// <summary>
    /// Initializes a new instance of the <see cref="WinRtLampArrayHandle"/> class.
    /// </summary>
    /// <param name="lampArray">The LampArray. Nothing else may keep it, so disposing the handle releases it.</param>
    public WinRtLampArrayHandle(LampArray lampArray)
    {
        this._lampArray = lampArray;
        lampArray.AvailabilityChanged += OnAvailabilityChanged;
    }

    #endregion

    #region Methods

    private void OnAvailabilityChanged(LampArray sender, object args)
    {
        if (_lampArray == null) return;

        AvailabilityChanged?.Invoke(sender.IsAvailable);
    }

    /// <summary>
    /// Waits until the device is available, at most for the specified time.
    /// </summary>
    /// <param name="timeout">How long to wait at most.</param>
    /// <param name="cancellationToken">The token to cancel the wait.</param>
    /// <returns>Whether the device is available.</returns>
    public async Task<bool> WaitUntilAvailableAsync(TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        TaskCompletionSource available = new(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnChanged(bool isAvailable)
        {
            if (isAvailable)
                available.TrySetResult();
        }

        AvailabilityChanged += OnChanged;
        try
        {
            // it may have become available before the handler was there
            if (IsAvailable) return true;

            await available.Task.WaitAsync(timeout, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (TimeoutException)
        {
            return IsAvailable;
        }
        finally
        {
            AvailabilityChanged -= OnChanged;
        }
    }

    /// <inheritdoc />
    public void SetColors(ReadOnlySpan<int> indices, ReadOnlySpan<byte> rgb)
    {
        LampArray lampArray = _lampArray ?? throw new ObjectDisposedException(nameof(WinRtLampArrayHandle));

        // WinRT takes arrays, they have to be as long as the lamps written
        Color[] colors = new Color[indices.Length];
        for (int i = 0; i < colors.Length; i++)
            colors[i] = Color.FromArgb(255, rgb[i * 3], rgb[(i * 3) + 1], rgb[(i * 3) + 2]);

        lampArray.SetColorsForIndices(colors, indices.ToArray());
    }

    /// <summary>
    /// Releases the LampArrays nothing references anymore, so Windows takes their devices back.
    /// </summary>
    /// <remarks>
    /// The projection keeps a COM reference per interface it used (ILampArray, ILampArray2 for the availability, ...), they are only released
    /// together once its wrapper is collected. Disposing the wrapper's native object only releases one of them, so the device stays taken.
    /// Right after FromIdAsync completed, its operation still holds the LampArray while it calls its completion handler, so it's collected
    /// a second time a moment later.
    /// It's a full collection, but it only runs when a device is read or released.
    /// Both run on the thread pool: the finalizers release the LampArrays, which waits until Windows took the device back, and that took seconds
    /// on a device that was still handed over.
    /// </remarks>
    public static void ReleaseUnreferenced()
    {
        ThreadPool.QueueUserWorkItem(static _ => Collect());
        _ = Task.Delay(SECOND_COLLECTION_DELAY).ContinueWith(static _ => Collect(), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
    }

    private static void Collect()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }

    /// <inheritdoc />
    /// <remarks>
    /// The handle stops right away, the LampArray is let go of on the thread pool, its calls may wait for Windows as well.
    /// </remarks>
    public void Dispose()
    {
        LampArray? lampArray = Interlocked.Exchange(ref _lampArray, null);
        if (lampArray == null) return;

        ThreadPool.QueueUserWorkItem(static release => release.Run(), new PendingRelease(this, lampArray), false);
    }

    #endregion

    #region Types

    // the LampArray is only kept in a field, so it's gone before the collection
    private sealed class PendingRelease(WinRtLampArrayHandle handle, LampArray lampArray)
    {
        private LampArray? _lampArray = lampArray;

        public void Run()
        {
            _lampArray!.AvailabilityChanged -= handle.OnAvailabilityChanged;
            _lampArray = null;
            ReleaseUnreferenced();
        }
    }

    #endregion
}
