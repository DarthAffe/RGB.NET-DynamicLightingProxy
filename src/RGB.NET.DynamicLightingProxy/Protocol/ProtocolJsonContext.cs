using System.Text.Json.Serialization;

namespace RGB.NET.DynamicLightingProxy.Protocol;

/// <summary>
/// The source generated JSON metadata of all messages, so they work without reflection (NativeAOT).
/// </summary>
/// <remarks>
/// Missing required fields and null in fields that can't be null fail the parse, fields it doesn't know are skipped.
/// </remarks>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
                             RespectNullableAnnotations = true,
                             NumberHandling = JsonNumberHandling.Strict)]
[JsonSerializable(typeof(HelloMessage))]
[JsonSerializable(typeof(ClaimMessage))]
[JsonSerializable(typeof(ReleaseMessage))]
[JsonSerializable(typeof(ColorsMessage))]
[JsonSerializable(typeof(WelcomeMessage))]
[JsonSerializable(typeof(ClaimedMessage))]
[JsonSerializable(typeof(ReleasedMessage))]
[JsonSerializable(typeof(DeviceAddedMessage))]
[JsonSerializable(typeof(DeviceRemovedMessage))]
[JsonSerializable(typeof(DeviceChangedMessage))]
[JsonSerializable(typeof(ErrorMessage))]
internal sealed partial class ProtocolJsonContext : JsonSerializerContext;
