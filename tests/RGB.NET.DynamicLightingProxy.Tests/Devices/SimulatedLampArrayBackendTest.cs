using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RGB.NET.DynamicLightingProxy.Devices;
using RGB.NET.DynamicLightingProxy.Protocol;

namespace RGB.NET.DynamicLightingProxy.Tests.Devices;

[TestClass]
public sealed class SimulatedLampArrayBackendTest
{
    #region Methods

    [TestMethod]
    public void TheKeyboardAndTheStripArePluggedInOnStart()
    {
        SimulatedLampArrayBackend backend = new();
        List<LampArrayDescription> added = [];
        backend.DeviceAdded += added.Add;

        backend.Start();
        backend.Start();

        Assert.HasCount(2, added);
        CollectionAssert.AreEqual(added, backend.Devices.ToList());
        Assert.AreEqual(1, added[0].Handle);
        Assert.AreEqual("keyboard", added[0].Kind);
        Assert.AreEqual(2, added[1].Handle);
        Assert.HasCount(30, added[1].Lamps);
    }

    [TestMethod]
    public void TheKeyboardHasTheKeysOfAUSKeyboard()
    {
        LampArrayDescription keyboard = SimulatedDevices.CreateKeyboard();

        LampInfo a = keyboard.Lamps.Single(l => l.VirtualKey == 'A');
        Assert.AreEqual(0x04, a.Usage);
        Assert.AreEqual(0x1D, keyboard.Lamps.Single(l => l.VirtualKey == 'Z').Usage);
        Assert.AreEqual(0x27, keyboard.Lamps.Single(l => l.VirtualKey == '0').Usage);
        Assert.HasCount(36, keyboard.Lamps.Where(l => l.Usage != 0));

        LampInfo status = keyboard.Lamps[^1];
        Assert.AreEqual("FFFFFF", status.FixedColor);
        Assert.AreEqual(0, status.Usage);

        // every lamp lies in the bounding box
        Assert.IsTrue(keyboard.Lamps.All(l => (l.X > 0) && (l.X < keyboard.Size.Width) && (l.Y > 0) && (l.Y < keyboard.Size.Height)));
    }

    [TestMethod]
    public async Task AnUnpluggedDeviceIsGoneAndItsHandlesFail()
    {
        SimulatedLampArrayBackend backend = new();
        backend.Start();
        List<int> removed = [];
        backend.DeviceRemoved += removed.Add;
        ILampArrayHandle handle = (await backend.OpenAsync(1))!;

        backend.Unplug(1);
        backend.Unplug(1);

        CollectionAssert.AreEqual(new[] { 1 }, removed);
        Assert.HasCount(1, backend.Devices);
        Assert.IsFalse(handle.IsAvailable);
        Assert.ThrowsExactly<System.InvalidOperationException>(() => handle.SetColors([0], [1, 2, 3]));
        Assert.IsNull(await backend.OpenAsync(1));
        Assert.IsNull(backend.GetColors(1));
    }

    [TestMethod]
    public async Task APluggedInDeviceGetsANewHandle()
    {
        SimulatedLampArrayBackend backend = new();
        backend.Start();

        backend.Unplug(2);
        LampArrayDescription again = backend.Plug(SimulatedDevices.CreateStrip());

        Assert.AreEqual(3, again.Handle);
        Assert.IsNotNull(await backend.OpenAsync(3));
    }

    [TestMethod]
    public async Task TheAvailabilityReachesTheOpenHandles()
    {
        SimulatedLampArrayBackend backend = new();
        backend.Start();
        ILampArrayHandle first = (await backend.OpenAsync(1))!;
        ILampArrayHandle second = (await backend.OpenAsync(1))!;
        List<bool> changes = [];
        first.AvailabilityChanged += changes.Add;
        second.AvailabilityChanged += changes.Add;

        backend.SetAvailable(1, false);
        backend.SetAvailable(1, false);
        second.Dispose();
        backend.SetAvailable(1, true);

        CollectionAssert.AreEqual(new[] { false, false, true }, changes);
        Assert.IsTrue(first.IsAvailable);
        Assert.IsFalse(second.IsAvailable);
    }

    #endregion
}
