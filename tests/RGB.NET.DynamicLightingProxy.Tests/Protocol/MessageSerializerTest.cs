using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RGB.NET.DynamicLightingProxy.Protocol;

namespace RGB.NET.DynamicLightingProxy.Tests.Protocol;

[TestClass]
public sealed class MessageSerializerTest
{
    #region Methods

    private static string Serialize(IMessage message) => Encoding.UTF8.GetString(MessageSerializer.Serialize(message));

    private static IMessage? Parse(string line) => MessageSerializer.Parse(Encoding.UTF8.GetBytes(line));

    private static void AssertInvalid(string line, string? request)
    {
        ProtocolException exception = Assert.ThrowsExactly<ProtocolException>(() => Parse(line));
        Assert.AreEqual(ErrorCodes.INVALID_MESSAGE, exception.Code, line);
        Assert.AreEqual(request, exception.Request, line);
    }

    [TestMethod]
    public void EveryMessageIsWrittenAsOneLineInTheDocumentedFormat()
    {
        foreach ((IMessage message, string line) in TestMessages.All())
        {
            string written = Serialize(message);
            Assert.AreEqual(line + "\n", written, message.Type);
            ProtocolSchema.AssertValid(written);
        }
    }

    [TestMethod]
    public void EveryMessageIsReadBackTheSame()
    {
        foreach ((IMessage message, string line) in TestMessages.All())
        {
            IMessage? read = Parse(line);
            Assert.IsNotNull(read, message.Type);
            Assert.AreEqual(message.GetType(), read.GetType());
            Assert.AreEqual(line + "\n", Serialize(read), message.Type);
        }
    }

    [TestMethod]
    public void TheClientMessagesAreRead()
    {
        HelloMessage hello = (HelloMessage)Parse("""{"type":"hello","protocol":1,"client":"Artemis"}""")!;
        Assert.AreEqual(1, hello.Protocol);
        Assert.AreEqual("Artemis", hello.Client);

        ColorsMessage colors = (ColorsMessage)Parse("""{"type":"colors","device":7,"colors":"ff00aa"}""")!;
        Assert.AreEqual(7, colors.Device);
        Assert.AreEqual("ff00aa", colors.Colors);
    }

    [TestMethod]
    public void FieldsAndTypesThatArentKnownAreIgnored()
    {
        Assert.IsNull(Parse("""{"type":"future","stuff":[1,{"type":"claim"}]}"""));

        ClaimMessage claim = (ClaimMessage)Parse("""{"extra":{"a":[1,2]},"device":3,"type":"claim","more":null}""")!;
        Assert.AreEqual(3, claim.Device);

        // only the type of the message counts, not one of a nested object
        Assert.IsInstanceOfType<ClaimMessage>(Parse("""{"type":"claim","device":3,"meta":{"type":"release"}}"""));
    }

    [TestMethod]
    public void TheDeviceKeepsItsFieldsInDeviceAdded()
    {
        DeviceAddedMessage added = (DeviceAddedMessage)Parse(TestMessages.DEVICE_ADDED_LINE)!;
        Assert.AreEqual(TestMessages.DEVICE_ID, added.Id);
        Assert.AreEqual(2, added.Lamps.Count);
        Assert.AreEqual("00FF00", added.Lamps[1].FixedColor);
        Assert.IsNull(added.Lamps[0].FixedColor);
        Assert.AreEqual(66.5, added.Lamps[1].Y);
    }

    [TestMethod]
    public void LinesThatArentMessagesAreInvalid()
    {
        AssertInvalid("not json", null);
        AssertInvalid("[1,2]", null);
        AssertInvalid("\"hello\"", null);
        AssertInvalid("""{"device":1}""", null);
        AssertInvalid("""{"type":5}""", null);
        AssertInvalid("""{"type":{"name":"claim"}}""", null);
        AssertInvalid("""{"type":"claim","device":1} {"type":"claim","device":2}""", null);
        AssertInvalid("""{"type":"future","broken":""", null);
    }

    [TestMethod]
    public void MessagesWithMissingOrWrongFieldsAreInvalid()
    {
        AssertInvalid("""{"type":"claim"}""", "claim");
        AssertInvalid("""{"type":"claim","device":"3"}""", "claim");
        AssertInvalid("""{"type":"claim","device":3.5}""", "claim");
        AssertInvalid("""{"type":"claim","device":null}""", "claim");
        AssertInvalid("""{"type":"hello","protocol":1}""", "hello");
        AssertInvalid("""{"type":"hello","protocol":1,"client":null}""", "hello");
        AssertInvalid("""{"type":"colors","device":3,"colors":12}""", "colors");
    }

    #endregion
}
