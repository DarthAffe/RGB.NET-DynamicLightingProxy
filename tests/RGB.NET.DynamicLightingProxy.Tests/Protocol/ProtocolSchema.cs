using System;
using System.IO;
using System.Text.Json;
using Json.Schema;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace RGB.NET.DynamicLightingProxy.Tests.Protocol;

/// <summary>
/// The schema of the protocol (protocol.schema.json), to check messages against it.
/// </summary>
internal static class ProtocolSchema
{
    #region Properties & Fields

    /// <summary>
    /// Gets the text of the schema.
    /// </summary>
    public static string Text { get; } = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "protocol.schema.json"));

    /// <summary>
    /// Gets the schema.
    /// </summary>
    public static JsonSchema Schema { get; } = JsonSchema.FromText(Text);

    #endregion

    #region Methods

    /// <summary>
    /// Fails if the specified message doesn't match the schema.
    /// </summary>
    /// <param name="json">The message, a line may still end with its line break.</param>
    public static void AssertValid(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        EvaluationResults results = Schema.Evaluate(document.RootElement, new EvaluationOptions { OutputFormat = OutputFormat.List });
        Assert.IsTrue(results.IsValid, $"Not valid against the schema: {json}{Environment.NewLine}{JsonSerializer.Serialize(results)}");
    }

    /// <summary>
    /// Fails if the specified message matches the schema.
    /// </summary>
    /// <param name="json">The message.</param>
    public static void AssertInvalid(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        Assert.IsFalse(Schema.Evaluate(document.RootElement).IsValid, $"Valid against the schema: {json}");
    }

    #endregion
}
