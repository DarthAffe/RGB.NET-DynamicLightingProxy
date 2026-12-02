using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Json.Schema;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RGB.NET.DynamicLightingProxy.Protocol;

namespace RGB.NET.DynamicLightingProxy.Tests.Protocol;

/// <summary>
/// Checks PROTOCOL.md and protocol.schema.json against each other and against the code.
/// </summary>
[TestClass]
public sealed class ProtocolDocumentationTest
{
    #region Properties & Fields

    private static readonly string DOCUMENTATION = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "PROTOCOL.md"));

    #endregion

    #region Methods

    // every line of the ```json blocks is a message
    private static List<string> GetExampleMessages()
    {
        List<string> messages = [];
        bool inJson = false;
        foreach (string line in DOCUMENTATION.Split('\n').Select(l => l.TrimEnd('\r')))
        {
            if (line.StartsWith("```", StringComparison.Ordinal))
                inJson = !inJson && (line == "```json");
            else if (inJson && (line.Length > 0))
                messages.Add(line);
        }

        return messages;
    }

    [TestMethod]
    public void TheSchemaIsAValidSchema()
    {
        using System.Text.Json.JsonDocument document = System.Text.Json.JsonDocument.Parse(ProtocolSchema.Text);
        Assert.IsTrue(MetaSchemas.Draft202012.Evaluate(document.RootElement).IsValid);
    }

    [TestMethod]
    public void TheExamplesAreValidMessages()
    {
        List<string> messages = GetExampleMessages();
        Assert.IsGreaterThanOrEqualTo(10, messages.Count, "The examples weren't found.");

        foreach (string message in messages)
        {
            ProtocolSchema.AssertValid(message);
            Assert.IsNotNull(MessageSerializer.Parse(Encoding.UTF8.GetBytes(message)), message);
        }
    }

    [TestMethod]
    public void TheSchemaRejectsBrokenMessages()
    {
        ProtocolSchema.AssertInvalid("""{"type":"claim"}""");
        ProtocolSchema.AssertInvalid("""{"type":"claim","device":"3"}""");
        ProtocolSchema.AssertInvalid("""{"type":"colors","device":3,"colors":"FF00"}""");
        ProtocolSchema.AssertInvalid("""{"type":"future"}""");
        ProtocolSchema.AssertInvalid("""{"type":"deviceChanged","device":3,"available":true}""");
        ProtocolSchema.AssertInvalid(TestMessages.DEVICE_ADDED_LINE.Replace("\"fixedColor\":\"00FF00\"", "\"fixedColor\":\"green\"", StringComparison.Ordinal));
    }

    [TestMethod]
    public void TheNamesOfTheCodeAreDocumented()
    {
        foreach (string name in ErrorCodes.ALL.Concat(LampArrayKindNames.ALL).Concat(LampPurposeNames.ALL))
        {
            Assert.Contains($"`{name}`", DOCUMENTATION, $"{name} isn't in PROTOCOL.md.");
            Assert.Contains(name, ProtocolSchema.Text, $"{name} isn't in protocol.schema.json.");
        }
    }

    [TestMethod]
    public void TheConstantsAreDocumented()
    {
        Assert.Contains($@"`\\.\pipe\{ProtocolConstants.PIPE_NAME}`", DOCUMENTATION);
        Assert.Contains($"currently `{ProtocolConstants.VERSION}`", DOCUMENTATION);
        Assert.Contains($"at most {ProtocolConstants.MAX_LINE_LENGTH / (1024 * 1024)} MiB long", DOCUMENTATION);
    }

    #endregion
}
