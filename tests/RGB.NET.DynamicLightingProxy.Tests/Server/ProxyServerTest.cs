using System;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RGB.NET.DynamicLightingProxy.Devices;
using RGB.NET.DynamicLightingProxy.Protocol;
using RGB.NET.DynamicLightingProxy.Server;

namespace RGB.NET.DynamicLightingProxy.Tests.Server;

[TestClass]
public sealed class ProxyServerTest
{
    #region Constants

    private static readonly TimeSpan QUIET = TimeSpan.FromMilliseconds(200);

    #endregion

    #region Methods

    private static async Task ClaimAsync(TestClient client, int device)
    {
        await client.SendAsync(new ClaimMessage { Device = device });
        Assert.AreEqual(device, (await client.ReceiveAsync<ClaimedMessage>()).Device);

        DeviceChangedMessage changed = await client.ReceiveAsync<DeviceChangedMessage>();
        Assert.AreEqual(device, changed.Device);
        Assert.IsTrue(changed.Owner?.You);
    }

    [TestMethod]
    public async Task HelloIsAnsweredWithAllDevices()
    {
        await using TestProxy proxy = new();
        (TestClient client, WelcomeMessage welcome) = await TestClient.JoinAsync(proxy.PipeName, "Test");
        await using TestClient joined = client;

        Assert.AreEqual(1, welcome.Protocol);
        Assert.AreEqual("1.2.3", welcome.Proxy);
        Assert.HasCount(2, welcome.Devices);

        DeviceInfo keyboard = welcome.Devices[0];
        Assert.AreEqual(proxy.Keyboard.Handle, keyboard.Device);
        Assert.AreEqual("keyboard", keyboard.Kind);
        Assert.AreEqual(10, keyboard.MinUpdateInterval);
        Assert.HasCount(proxy.Keyboard.Lamps.Count, keyboard.Lamps);
        Assert.IsNull(keyboard.Available);
        Assert.IsNull(keyboard.Owner);
    }

    [TestMethod]
    public async Task AnUnsupportedProtocolIsRefused()
    {
        await using TestProxy proxy = new();
        await using TestClient client = await TestClient.ConnectAsync(proxy.PipeName);

        await client.SendAsync(new HelloMessage { Protocol = 2, Client = "Test" });

        ErrorMessage error = await client.ReceiveErrorAsync(ErrorCodes.UNSUPPORTED_PROTOCOL);
        CollectionAssert.AreEqual(new[] { 1 }, error.Supported!.ToArray());
        Assert.AreEqual(0, await client.ReadToEndAsync());
    }

    [TestMethod]
    public async Task TheFirstMessageHasToBeHello()
    {
        await using TestProxy proxy = new();
        foreach (string line in new[] { """{"type":"claim","device":1}""", "not json", """{"type":"future"}""" })
        {
            await using TestClient client = await TestClient.ConnectAsync(proxy.PipeName);
            await client.SendAsync(line);

            await client.ReceiveErrorAsync(ErrorCodes.HELLO_REQUIRED);
            Assert.AreEqual(0, await client.ReadToEndAsync(), line);
        }
    }

    [TestMethod]
    public async Task InvalidMessagesAreAnsweredAndTheSessionGoesOn()
    {
        await using TestProxy proxy = new();
        await using TestClient client = (await TestClient.JoinAsync(proxy.PipeName, "Test")).client;

        await client.SendAsync("not json");
        Assert.IsNull((await client.ReceiveErrorAsync(ErrorCodes.INVALID_MESSAGE)).Request);

        await client.SendAsync("""{"type":"claim","device":"one"}""");
        Assert.AreEqual(ClaimMessage.TYPE, (await client.ReceiveErrorAsync(ErrorCodes.INVALID_MESSAGE)).Request);

        await client.SendAsync(new HelloMessage { Protocol = 1, Client = "Again" });
        Assert.AreEqual(HelloMessage.TYPE, (await client.ReceiveErrorAsync(ErrorCodes.INVALID_MESSAGE)).Request);

        await ClaimAsync(client, proxy.Keyboard.Handle);
    }

    [TestMethod]
    public async Task UnknownMessagesAreIgnored()
    {
        await using TestProxy proxy = new();
        await using TestClient client = (await TestClient.JoinAsync(proxy.PipeName, "Test")).client;

        await client.SendAsync("""{"type":"future","stuff":[1,2,3]}""");
        await client.SendAsync("""{"type":"released","device":1}""");
        await client.SendAsync("""{"type":"claim","device":1,"priority":"high"}""");

        Assert.AreEqual(1, (await client.ReceiveAsync<ClaimedMessage>()).Device);
    }

    [TestMethod]
    public async Task AClaimIsAnsweredAndAnnouncedToEveryone()
    {
        await using TestProxy proxy = new();
        await using TestClient owner = (await TestClient.JoinAsync(proxy.PipeName, "Owner")).client;
        await using TestClient other = (await TestClient.JoinAsync(proxy.PipeName, "Other")).client;

        await owner.SendAsync(new ClaimMessage { Device = proxy.Keyboard.Handle });

        Assert.AreEqual(proxy.Keyboard.Handle, (await owner.ReceiveAsync<ClaimedMessage>()).Device);
        DeviceChangedMessage toOwner = await owner.ReceiveAsync<DeviceChangedMessage>();
        Assert.AreEqual(new DeviceOwner { Client = "Owner", You = true }, toOwner.Owner);
        Assert.IsTrue(toOwner.Available);

        DeviceChangedMessage toOther = await other.ReceiveAsync<DeviceChangedMessage>();
        Assert.AreEqual(new DeviceOwner { Client = "Owner", You = false }, toOther.Owner);
        Assert.IsTrue(toOther.Available);

        Assert.HasCount(1, proxy.Backend.GetOpenHandles(proxy.Keyboard.Handle));

        // a client joining later sees the claim in its welcome
        (TestClient late, WelcomeMessage welcome) = await TestClient.JoinAsync(proxy.PipeName, "Late");
        await using TestClient lateJoined = late;
        Assert.AreEqual(new DeviceOwner { Client = "Owner", You = false }, welcome.Devices[0].Owner);
    }

    [TestMethod]
    public async Task AClaimedDeviceStaysWithItsOwner()
    {
        await using TestProxy proxy = new();
        await using TestClient owner = (await TestClient.JoinAsync(proxy.PipeName, "Owner")).client;
        await using TestClient other = (await TestClient.JoinAsync(proxy.PipeName, "Other")).client;
        await ClaimAsync(owner, proxy.Keyboard.Handle);
        await other.ReceiveAsync<DeviceChangedMessage>();

        await other.SendAsync(new ClaimMessage { Device = proxy.Keyboard.Handle });
        ErrorMessage error = await other.ReceiveErrorAsync(ErrorCodes.CLAIMED);
        Assert.AreEqual(new DeviceOwner { Client = "Owner", You = false }, error.Owner);
        Assert.AreEqual(ClaimMessage.TYPE, error.Request);
        Assert.AreEqual(proxy.Keyboard.Handle, error.Device);

        // claiming it again only answers
        await owner.SendAsync(new ClaimMessage { Device = proxy.Keyboard.Handle });
        await owner.ReceiveAsync<ClaimedMessage>();
        await owner.AssertNothingAsync(QUIET);
        Assert.HasCount(1, proxy.Backend.GetOpenHandles(proxy.Keyboard.Handle));

        await other.SendAsync(new ClaimMessage { Device = 99 });
        await other.ReceiveErrorAsync(ErrorCodes.UNKNOWN_DEVICE);
    }

    [TestMethod]
    public async Task TheColorsReachTheDevice()
    {
        await using TestProxy proxy = new();
        await using TestClient client = (await TestClient.JoinAsync(proxy.PipeName, "Test")).client;
        await ClaimAsync(client, proxy.Strip.Handle);

        await client.SendAsync(new ColorsMessage { Device = proxy.Strip.Handle, Colors = TestProxy.Colors(proxy.Strip, "ff8000") });

        byte[] expected = [.. Enumerable.Repeat(new byte[] { 0xFF, 0x80, 0x00 }, proxy.Strip.Lamps.Count).SelectMany(c => c)];
        await TestProxy.WaitForAsync(() => proxy.Backend.GetColors(proxy.Strip.Handle)!.SequenceEqual(expected), "the colors on the strip");
        await client.AssertNothingAsync(QUIET);
    }

    [TestMethod]
    public async Task ColorsThatCantBeSetAreAnswered()
    {
        await using TestProxy proxy = new();
        await using TestClient client = (await TestClient.JoinAsync(proxy.PipeName, "Test")).client;
        await ClaimAsync(client, proxy.Strip.Handle);

        await client.SendAsync(new ColorsMessage { Device = 99, Colors = "FF0000" });
        Assert.AreEqual(ColorsMessage.TYPE, (await client.ReceiveErrorAsync(ErrorCodes.UNKNOWN_DEVICE)).Request);

        await client.SendAsync(new ColorsMessage { Device = proxy.Keyboard.Handle, Colors = TestProxy.Colors(proxy.Keyboard, "FF0000") });
        Assert.AreEqual(proxy.Keyboard.Handle, (await client.ReceiveErrorAsync(ErrorCodes.NOT_CLAIMED)).Device);

        await client.SendAsync(new ColorsMessage { Device = proxy.Strip.Handle, Colors = "FF0000" });
        await client.ReceiveErrorAsync(ErrorCodes.INVALID_COLORS);

        await client.SendAsync(new ColorsMessage { Device = proxy.Strip.Handle, Colors = TestProxy.Colors(proxy.Strip, "GG0000") });
        await client.ReceiveErrorAsync(ErrorCodes.INVALID_COLORS);

        Assert.IsTrue(proxy.Backend.GetColors(proxy.Strip.Handle)!.All(b => b == 0));
    }

    [TestMethod]
    public async Task AReleaseGivesTheDeviceBack()
    {
        await using TestProxy proxy = new();
        await using TestClient owner = (await TestClient.JoinAsync(proxy.PipeName, "Owner")).client;
        await using TestClient other = (await TestClient.JoinAsync(proxy.PipeName, "Other")).client;
        await ClaimAsync(owner, proxy.Keyboard.Handle);
        await other.ReceiveAsync<DeviceChangedMessage>();

        await other.SendAsync(new ReleaseMessage { Device = proxy.Keyboard.Handle });
        await other.ReceiveErrorAsync(ErrorCodes.NOT_CLAIMED);

        await owner.SendAsync(new ReleaseMessage { Device = proxy.Keyboard.Handle });
        Assert.AreEqual(proxy.Keyboard.Handle, (await owner.ReceiveAsync<ReleasedMessage>()).Device);
        foreach (TestClient client in new[] { owner, other })
        {
            DeviceChangedMessage changed = await client.ReceiveAsync<DeviceChangedMessage>();
            Assert.IsNull(changed.Owner);
            Assert.IsNull(changed.Available);
        }

        Assert.IsEmpty(proxy.Backend.GetOpenHandles(proxy.Keyboard.Handle));

        await owner.SendAsync(new ColorsMessage { Device = proxy.Keyboard.Handle, Colors = TestProxy.Colors(proxy.Keyboard, "FF0000") });
        await owner.ReceiveErrorAsync(ErrorCodes.NOT_CLAIMED);

        // now the other one can have it
        await ClaimAsync(other, proxy.Keyboard.Handle);
    }

    [TestMethod]
    public async Task ADisconnectReleasesTheClaims()
    {
        await using TestProxy proxy = new();
        await using TestClient owner = (await TestClient.JoinAsync(proxy.PipeName, "Owner")).client;
        await using TestClient other = (await TestClient.JoinAsync(proxy.PipeName, "Other")).client;
        await ClaimAsync(owner, proxy.Keyboard.Handle);
        await ClaimAsync(owner, proxy.Strip.Handle);
        await other.ReceiveAsync<DeviceChangedMessage>();
        await other.ReceiveAsync<DeviceChangedMessage>();

        await owner.DisposeAsync();

        int[] released = [(await other.ReceiveAsync<DeviceChangedMessage>()).Device, (await other.ReceiveAsync<DeviceChangedMessage>()).Device];
        CollectionAssert.AreEquivalent(new[] { proxy.Keyboard.Handle, proxy.Strip.Handle }, released);
        Assert.IsEmpty(proxy.Backend.GetOpenHandles(proxy.Keyboard.Handle));
        Assert.IsEmpty(proxy.Backend.GetOpenHandles(proxy.Strip.Handle));
    }

    [TestMethod]
    public async Task PluggedAndUnpluggedDevicesAreAnnounced()
    {
        await using TestProxy proxy = new();
        await using TestClient client = (await TestClient.JoinAsync(proxy.PipeName, "Test")).client;
        await ClaimAsync(client, proxy.Keyboard.Handle);

        LampArrayDescription plugged = proxy.Backend.Plug(SimulatedDevices.CreateStrip());
        DeviceAddedMessage added = await client.ReceiveAsync<DeviceAddedMessage>();
        Assert.AreEqual(plugged.Handle, added.Device);
        Assert.IsNull(added.Owner);
        Assert.HasCount(30, added.Lamps);

        proxy.Backend.Unplug(proxy.Keyboard.Handle);
        Assert.AreEqual(proxy.Keyboard.Handle, (await client.ReceiveAsync<DeviceRemovedMessage>()).Device);

        await client.SendAsync(new ColorsMessage { Device = proxy.Keyboard.Handle, Colors = TestProxy.Colors(proxy.Keyboard, "FF0000") });
        await client.ReceiveErrorAsync(ErrorCodes.UNKNOWN_DEVICE);
    }

    [TestMethod]
    public async Task TheAvailabilityIsAnnounced()
    {
        await using TestProxy proxy = new();
        await using TestClient owner = (await TestClient.JoinAsync(proxy.PipeName, "Owner")).client;
        await using TestClient other = (await TestClient.JoinAsync(proxy.PipeName, "Other")).client;
        await ClaimAsync(owner, proxy.Strip.Handle);
        await other.ReceiveAsync<DeviceChangedMessage>();

        foreach (bool isAvailable in new[] { false, true })
        {
            proxy.Backend.SetAvailable(proxy.Strip.Handle, isAvailable);
            foreach (TestClient client in new[] { owner, other })
            {
                DeviceChangedMessage changed = await client.ReceiveAsync<DeviceChangedMessage>();
                Assert.AreEqual(isAvailable, changed.Available);
                Assert.AreEqual("Owner", changed.Owner?.Client);
            }
        }
    }

    [TestMethod]
    public async Task AClientThatDoesntReadIsDisconnected()
    {
        await using TestProxy proxy = new(queueCapacity: 64);
        await using TestClient owner = (await TestClient.JoinAsync(proxy.PipeName, "Owner")).client;
        await using TestClient sleeper = (await TestClient.JoinAsync(proxy.PipeName, "Sleeper")).client;
        await ClaimAsync(owner, proxy.Strip.Handle);

        // more than fit into the buffer of the pipe and the queue; the owner reads them, paced so its own queue never fills
        int ownerReceived = 0;
        Task reading = Task.Run(async () =>
        {
            for (int i = 0; i < 2000; i++)
            {
                await owner.ReceiveAsync<DeviceChangedMessage>();
                Interlocked.Increment(ref ownerReceived);
            }
        });

        for (int i = 0; i < 1000; i++)
        {
            proxy.Backend.SetAvailable(proxy.Strip.Handle, false);
            proxy.Backend.SetAvailable(proxy.Strip.Handle, true);

            int sent = (i + 1) * 2;
            if ((i % 25) == 24)
                await TestProxy.WaitForAsync(() => Volatile.Read(ref ownerReceived) >= sent, "the owner to read");
        }

        await reading;

        // what got through comes, then the connection is closed
        int received = await sleeper.ReadToEndAsync();
        Assert.IsLessThan(2000, received);

        // the others go on
        await owner.SendAsync(new ColorsMessage { Device = proxy.Strip.Handle, Colors = TestProxy.Colors(proxy.Strip, "00FF00") });
        await owner.AssertNothingAsync(QUIET);
    }

    [TestMethod]
    public async Task ALineThatsTooLongCloses()
    {
        await using TestProxy proxy = new();
        await using TestClient client = (await TestClient.JoinAsync(proxy.PipeName, "Test")).client;

        await client.SendAsync(new string('x', ProtocolConstants.MAX_LINE_LENGTH + 1));

        await client.ReceiveErrorAsync(ErrorCodes.MESSAGE_TOO_LONG);
        Assert.AreEqual(0, await client.ReadToEndAsync());
    }

    [TestMethod]
    public async Task ClientNamesAreCleanedAndShortened()
    {
        await using TestProxy proxy = new();
        await using TestClient owner = (await TestClient.JoinAsync(proxy.PipeName, " Bad\r\nName" + new string('x', 100))).client;
        await using TestClient other = (await TestClient.JoinAsync(proxy.PipeName, " \t ")).client;
        await ClaimAsync(owner, proxy.Keyboard.Handle);

        string expected = "BadName" + new string('x', 64 - 7);
        Assert.AreEqual(new DeviceOwner { Client = expected, You = false }, (await other.ReceiveAsync<DeviceChangedMessage>()).Owner);
        CollectionAssert.AreEquivalent(new[] { expected, "unnamed" }, proxy.Server.GetStatus().Clients.ToArray());

        // a surrogate pair at the end isn't split
        await using TestClient emoji = (await TestClient.JoinAsync(proxy.PipeName, new string('x', 63) + "\U0001F600")).client;
        await emoji.SendAsync(new ClaimMessage { Device = proxy.Strip.Handle });
        await emoji.ReceiveAsync<ClaimedMessage>();
        Assert.AreEqual(new DeviceOwner { Client = new string('x', 63), You = true }, (await emoji.ReceiveAsync<DeviceChangedMessage>()).Owner);
    }

    [TestMethod]
    public async Task AFailedOpenFreesTheDeviceForEveryone()
    {
        await using TestProxy proxy = new();
        TaskCompletionSource opening = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<bool> opened = new(TaskCreationOptions.RunContinuationsAsynchronously);
        proxy.Backend.Opening = (_, _) =>
        {
            opening.TrySetResult();
            return opened.Task;
        };

        await using TestClient owner = (await TestClient.JoinAsync(proxy.PipeName, "Owner")).client;
        await owner.SendAsync(new ClaimMessage { Device = proxy.Keyboard.Handle });
        await opening.Task.WaitAsync(TestClient.TIMEOUT);

        // a client joining while the device opens sees the owner already
        (TestClient late, WelcomeMessage welcome) = await TestClient.JoinAsync(proxy.PipeName, "Late");
        await using TestClient lateJoined = late;
        Assert.AreEqual(new DeviceOwner { Client = "Owner", You = false }, welcome.Devices[0].Owner);

        opened.SetResult(false);

        await owner.ReceiveErrorAsync(ErrorCodes.UNKNOWN_DEVICE);
        Assert.IsNull((await owner.ReceiveAsync<DeviceChangedMessage>()).Owner);
        Assert.IsNull((await late.ReceiveAsync<DeviceChangedMessage>()).Owner);
        Assert.IsEmpty(proxy.Backend.GetOpenHandles(proxy.Keyboard.Handle));
    }

    [TestMethod]
    public async Task StoppingCancelsAnOpenThatHangs()
    {
        TestProxy proxy = new();
        TaskCompletionSource opening = new(TaskCreationOptions.RunContinuationsAsynchronously);
        proxy.Backend.Opening = async (_, cancellationToken) =>
        {
            opening.TrySetResult();
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return true;
        };

        await using TestClient client = (await TestClient.JoinAsync(proxy.PipeName, "Test")).client;
        await client.SendAsync(new ClaimMessage { Device = proxy.Keyboard.Handle });
        await opening.Task.WaitAsync(TestClient.TIMEOUT);

        await proxy.DisposeAsync().AsTask().WaitAsync(TestClient.TIMEOUT);

        await client.ReadToEndAsync();
        Assert.IsEmpty(proxy.Backend.GetOpenHandles(proxy.Keyboard.Handle));
    }

    [TestMethod]
    public async Task UnpluggingADeviceEndsItsOpen()
    {
        await using TestProxy proxy = new();
        TaskCompletionSource opening = new(TaskCreationOptions.RunContinuationsAsynchronously);
        proxy.Backend.Opening = async (_, cancellationToken) =>
        {
            opening.TrySetResult();
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return true;
        };

        await using TestClient client = (await TestClient.JoinAsync(proxy.PipeName, "Test")).client;
        await client.SendAsync(new ClaimMessage { Device = proxy.Keyboard.Handle });
        await opening.Task.WaitAsync(TestClient.TIMEOUT);

        proxy.Backend.Unplug(proxy.Keyboard.Handle);

        Assert.AreEqual(proxy.Keyboard.Handle, (await client.ReceiveAsync<DeviceRemovedMessage>()).Device);
        Assert.AreEqual(proxy.Keyboard.Handle, (await client.ReceiveErrorAsync(ErrorCodes.UNKNOWN_DEVICE)).Device);

        // the session goes on
        proxy.Backend.Opening = null;
        await ClaimAsync(client, proxy.Strip.Handle);
    }

    [TestMethod]
    public async Task ASecondProxyCantTakeThePipe()
    {
        await using TestProxy proxy = new();
        await using SimulatedLampArrayBackend backend = new(false);
        await using ProxyServer second = new(backend, new ProxyServerOptions { PipeName = proxy.PipeName }, NullLogger.Instance);

        Assert.ThrowsExactly<Win32Exception>(second.Start);
    }

    [TestMethod]
    public async Task StoppingReleasesTheDevicesAndClosesTheSessions()
    {
        TestProxy proxy = new();
        await using TestClient client = (await TestClient.JoinAsync(proxy.PipeName, "Test")).client;
        await ClaimAsync(client, proxy.Keyboard.Handle);

        await proxy.DisposeAsync();

        Assert.AreEqual(0, await client.ReadToEndAsync());
        Assert.IsEmpty(proxy.Backend.GetOpenHandles(proxy.Keyboard.Handle));
    }

    #endregion
}
