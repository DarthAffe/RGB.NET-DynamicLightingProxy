using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RGB.NET.DynamicLightingProxy.Devices;

namespace RGB.NET.DynamicLightingProxy.Tests.Devices;

[TestClass]
public sealed class LampArrayWriterTest : IAsyncDisposable
{
    #region Constants

    private static readonly TimeSpan INTERVAL = TimeSpan.FromMilliseconds(10);

    private static readonly byte[] RED = [255, 0, 0, 255, 0, 0, 255, 0, 0];
    private static readonly byte[] GREEN = [0, 255, 0, 0, 255, 0, 0, 255, 0];
    private static readonly byte[] BLUE = [0, 0, 255, 0, 0, 255, 0, 0, 255];
    private static readonly byte[] RED_GREEN_RED = [255, 0, 0, 0, 255, 0, 255, 0, 0];

    #endregion

    #region Properties & Fields

    private readonly FakeTimeProvider _time = new();
    private SimulatedLampArrayBackend _backend = null!;
    private LampArrayDescription _device = null!;
    private SimulatedLampArrayHandle _handle = null!;
    private LampArrayWriter _writer = null!;

    #endregion

    #region Methods

    private async Task CreateAsync(TimeSpan interval)
    {
        _backend = new SimulatedLampArrayBackend(false);
        LampArrayDescription strip = SimulatedDevices.CreateStrip();
        _device = _backend.Plug(strip with { Lamps = [.. strip.Lamps.Take(3)], MinUpdateInterval = interval });
        _handle = (SimulatedLampArrayHandle)(await _backend.OpenAsync(_device.Handle))!;
        _writer = new LampArrayWriter(_handle, 3, interval, _time, NullLogger.Instance);
    }

    private (int[] indices, byte[] rgb) LastWrite => _handle.Writes[^1];

    [TestMethod]
    public async Task TheFirstFrameIsWrittenWhole()
    {
        await CreateAsync(INTERVAL);

        _writer.Submit(RED);

        Assert.HasCount(1, _handle.Writes);
        CollectionAssert.AreEqual(new[] { 0, 1, 2 }, LastWrite.indices);
        CollectionAssert.AreEqual(RED, LastWrite.rgb);
        CollectionAssert.AreEqual(RED, _backend.GetColors(_device.Handle));
    }

    [TestMethod]
    public async Task OnlyChangedLampsAreWritten()
    {
        await CreateAsync(INTERVAL);

        _writer.Submit(RED);
        _time.Advance(INTERVAL);
        _writer.Submit(RED_GREEN_RED);

        Assert.HasCount(2, _handle.Writes);
        CollectionAssert.AreEqual(new[] { 1 }, LastWrite.indices);
        CollectionAssert.AreEqual(new byte[] { 0, 255, 0 }, LastWrite.rgb);
        CollectionAssert.AreEqual(RED_GREEN_RED, _backend.GetColors(_device.Handle));
    }

    [TestMethod]
    public async Task TheSameFrameIsntWrittenAgain()
    {
        await CreateAsync(INTERVAL);

        _writer.Submit(RED);
        _time.Advance(INTERVAL);
        _writer.Submit(RED);
        _time.Advance(INTERVAL);

        Assert.HasCount(1, _handle.Writes);
    }

    [TestMethod]
    public async Task FramesWithinTheIntervalAreCoalescedToTheNewest()
    {
        await CreateAsync(INTERVAL);

        _writer.Submit(RED);
        _writer.Submit(GREEN);
        _writer.Submit(RED_GREEN_RED);
        Assert.HasCount(1, _handle.Writes);

        _time.Advance(INTERVAL - TimeSpan.FromMilliseconds(1));
        Assert.HasCount(1, _handle.Writes);

        _time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.HasCount(2, _handle.Writes);
        CollectionAssert.AreEqual(new[] { 1 }, LastWrite.indices);
        CollectionAssert.AreEqual(RED_GREEN_RED, _backend.GetColors(_device.Handle));
    }

    [TestMethod]
    public async Task AFrameAfterTheIntervalIsWrittenRightAway()
    {
        await CreateAsync(INTERVAL);

        _writer.Submit(RED);
        _time.Advance(TimeSpan.FromMilliseconds(25));
        _writer.Submit(GREEN);

        Assert.HasCount(2, _handle.Writes);
    }

    [TestMethod]
    public async Task WithoutAnIntervalEveryFrameIsWritten()
    {
        await CreateAsync(TimeSpan.Zero);

        _writer.Submit(RED);
        _writer.Submit(GREEN);
        _writer.Submit(BLUE);

        Assert.HasCount(3, _handle.Writes);
        CollectionAssert.AreEqual(BLUE, _backend.GetColors(_device.Handle));
    }

    [TestMethod]
    public async Task TheWholeFrameIsWrittenAgainOnceTheDeviceIsAvailable()
    {
        await CreateAsync(INTERVAL);
        List<bool> changes = [];
        _writer.AvailabilityChanged += changes.Add;

        _writer.Submit(RED);
        _backend.SetAvailable(_device.Handle, false);
        Assert.IsFalse(_writer.IsAvailable);

        // a foreground app shows something else in between, written colors aren't shown
        _time.Advance(INTERVAL);
        _writer.Submit(GREEN);
        CollectionAssert.AreEqual(RED, _backend.GetColors(_device.Handle));

        _time.Advance(INTERVAL);
        _backend.SetAvailable(_device.Handle, true);

        CollectionAssert.AreEqual(new[] { false, true }, changes);
        CollectionAssert.AreEqual(new[] { 0, 1, 2 }, LastWrite.indices);
        CollectionAssert.AreEqual(GREEN, _backend.GetColors(_device.Handle));
    }

    [TestMethod]
    public async Task TheFrameWrittenAgainKeepsTheInterval()
    {
        await CreateAsync(INTERVAL);

        _writer.Submit(RED);
        _backend.SetAvailable(_device.Handle, false);
        _backend.SetAvailable(_device.Handle, true);
        Assert.HasCount(1, _handle.Writes);

        _time.Advance(INTERVAL);
        Assert.HasCount(2, _handle.Writes);
        CollectionAssert.AreEqual(new[] { 0, 1, 2 }, LastWrite.indices);
    }

    [TestMethod]
    public async Task NothingIsWrittenAgainWithoutAFrame()
    {
        await CreateAsync(INTERVAL);

        _backend.SetAvailable(_device.Handle, false);
        _backend.SetAvailable(_device.Handle, true);
        _time.Advance(INTERVAL);

        Assert.IsEmpty(_handle.Writes);
    }

    [TestMethod]
    public async Task DisposingGivesTheDeviceBackAndStopsWriting()
    {
        await CreateAsync(INTERVAL);

        _writer.Submit(RED);
        _writer.Submit(GREEN);
        _writer.Dispose();
        _time.Advance(INTERVAL);
        _writer.Submit(BLUE);

        Assert.HasCount(1, _handle.Writes);
        Assert.IsTrue(_handle.IsDisposed);
        Assert.IsEmpty(_backend.GetOpenHandles(_device.Handle));
    }

    [TestMethod]
    public async Task AFailedWriteIsntThrown()
    {
        await CreateAsync(INTERVAL);

        _backend.Unplug(_device.Handle);
        _writer.Submit(RED);

        Assert.IsEmpty(_handle.Writes);
    }

    [TestMethod]
    public async Task FramesThatDontFitTheLampsAreRejected()
    {
        await CreateAsync(INTERVAL);

        Assert.ThrowsExactly<ArgumentException>(() => _writer.Submit(new byte[6]));
        Assert.ThrowsExactly<ArgumentException>(() => _writer.Submit(new byte[12]));
    }

    public async ValueTask DisposeAsync()
    {
        _writer?.Dispose();
        if (_backend != null)
            await _backend.DisposeAsync();
    }

    #endregion
}
