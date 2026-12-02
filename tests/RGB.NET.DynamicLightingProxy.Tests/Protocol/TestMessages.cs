using System.Collections.Generic;
using RGB.NET.DynamicLightingProxy.Protocol;

namespace RGB.NET.DynamicLightingProxy.Tests.Protocol;

/// <summary>
/// Contains messages with the exact lines they are written as. The device is the one of the example in PROTOCOL.md.
/// </summary>
internal static class TestMessages
{
    #region Constants

    public const string DEVICE_ID = @"\\?\HID#VID_1209&PID_0001&Col01#9&14020e86&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}";

    public const string DEVICE_ADDED_LINE = """{"type":"deviceAdded","device":3,"id":"\\\\?\\HID#VID_1209&PID_0001&Col01#9&14020e86&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}","name":"RGB.NET LampArray test","vendorId":4617,"productId":1,"version":258,"kind":"keyboard","size":{"width":152,"height":76,"depth":5},"minUpdateInterval":10,"available":null,"owner":null,"lamps":[{"x":9.5,"y":9.5,"z":0,"purposes":["control"],"levels":{"red":255,"green":255,"blue":255,"intensity":1},"fixedColor":null,"latency":2,"virtualKey":65,"usage":4},{"x":9.5,"y":66.5,"z":0,"purposes":["status"],"levels":{"red":0,"green":0,"blue":0,"intensity":255},"fixedColor":"00FF00","latency":2,"virtualKey":0,"usage":0}]}""";

    #endregion

    #region Methods

    public static DeviceInfo CreateDevice(bool? available = null, DeviceOwner? owner = null)
        => new()
        {
            Device = 3,
            Id = DEVICE_ID,
            Name = "RGB.NET LampArray test",
            VendorId = 0x1209,
            ProductId = 0x0001,
            Version = 0x0102,
            Kind = "keyboard",
            Size = new DeviceSize { Width = 152, Height = 76, Depth = 5 },
            MinUpdateInterval = 10,
            Available = available,
            Owner = owner,
            Lamps =
            [
                new LampInfo
                {
                    X = 9.5, Y = 9.5, Z = 0,
                    Purposes = ["control"],
                    Levels = new LampLevels { Red = 255, Green = 255, Blue = 255, Intensity = 1 },
                    FixedColor = null,
                    Latency = 2,
                    VirtualKey = 0x41,
                    Usage = 0x04
                },
                new LampInfo
                {
                    X = 9.5, Y = 66.5, Z = 0,
                    Purposes = ["status"],
                    Levels = new LampLevels { Red = 0, Green = 0, Blue = 0, Intensity = 255 },
                    FixedColor = "00FF00",
                    Latency = 2,
                    VirtualKey = 0,
                    Usage = 0
                }
            ]
        };

    /// <summary>
    /// Every message of the protocol with the line it's written as.
    /// </summary>
    public static IEnumerable<(IMessage message, string line)> All()
    {
        yield return (new HelloMessage { Protocol = 1, Client = "Artemis" }, """{"type":"hello","protocol":1,"client":"Artemis"}""");
        yield return (new ClaimMessage { Device = 3 }, """{"type":"claim","device":3}""");
        yield return (new ReleaseMessage { Device = 3 }, """{"type":"release","device":3}""");
        yield return (new ColorsMessage { Device = 3, Colors = "FF000000FF00" }, """{"type":"colors","device":3,"colors":"FF000000FF00"}""");

        yield return (new WelcomeMessage { Protocol = 1, Proxy = "1.0.0", Devices = [] }, """{"type":"welcome","protocol":1,"proxy":"1.0.0","devices":[]}""");
        yield return (new ClaimedMessage { Device = 3 }, """{"type":"claimed","device":3}""");
        yield return (new ReleasedMessage { Device = 3 }, """{"type":"released","device":3}""");
        yield return (new DeviceAddedMessage(CreateDevice()), DEVICE_ADDED_LINE);
        yield return (new DeviceRemovedMessage { Device = 3 }, """{"type":"deviceRemoved","device":3}""");
        yield return (new DeviceChangedMessage { Device = 3, Available = true, Owner = new DeviceOwner { Client = "Artemis", You = false } },
                      """{"type":"deviceChanged","device":3,"available":true,"owner":{"client":"Artemis","you":false}}""");
        yield return (new DeviceChangedMessage { Device = 3, Available = null, Owner = null }, """{"type":"deviceChanged","device":3,"available":null,"owner":null}""");
        yield return (new ErrorMessage { Code = ErrorCodes.HELLO_REQUIRED, Message = "The first message has to be hello." },
                      """{"type":"error","code":"helloRequired","message":"The first message has to be hello."}""");
        yield return (new ErrorMessage { Code = ErrorCodes.CLAIMED, Message = "The device is claimed by RGB.NET.", Request = "claim", Device = 3, Owner = new DeviceOwner { Client = "RGB.NET", You = false } },
                      """{"type":"error","code":"claimed","message":"The device is claimed by RGB.NET.","request":"claim","device":3,"owner":{"client":"RGB.NET","you":false}}""");
        yield return (new ErrorMessage { Code = ErrorCodes.UNSUPPORTED_PROTOCOL, Message = "The proxy speaks protocol 1.", Supported = [1] },
                      """{"type":"error","code":"unsupportedProtocol","message":"The proxy speaks protocol 1.","supported":[1]}""");
    }

    #endregion
}
