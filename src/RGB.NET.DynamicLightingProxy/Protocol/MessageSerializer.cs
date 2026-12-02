using System;
using System.Buffers;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace RGB.NET.DynamicLightingProxy.Protocol;

/// <summary>
/// Turns messages into lines of JSON and back.
/// </summary>
internal static class MessageSerializer
{
    #region Constants

    // device ids are full of '&' and '\', the default encoder would write '&' as &
    private static readonly JsonWriterOptions WRITER_OPTIONS = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static readonly JsonReaderOptions READER_OPTIONS = new() { MaxDepth = 16 };

    #endregion

    #region Methods

    /// <summary>
    /// Writes the specified message as one line, including its line break.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <returns>The UTF-8 bytes of the line.</returns>
    public static byte[] Serialize(IMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        ArrayBufferWriter<byte> buffer = new(256);
        using (Utf8JsonWriter writer = new(buffer, WRITER_OPTIONS))
        {
            switch (message)
            {
                case HelloMessage hello: Write(writer, hello, ProtocolJsonContext.Default.HelloMessage); break;
                case ClaimMessage claim: Write(writer, claim, ProtocolJsonContext.Default.ClaimMessage); break;
                case ReleaseMessage release: Write(writer, release, ProtocolJsonContext.Default.ReleaseMessage); break;
                case ColorsMessage colors: Write(writer, colors, ProtocolJsonContext.Default.ColorsMessage); break;
                case WelcomeMessage welcome: Write(writer, welcome, ProtocolJsonContext.Default.WelcomeMessage); break;
                case ClaimedMessage claimed: Write(writer, claimed, ProtocolJsonContext.Default.ClaimedMessage); break;
                case ReleasedMessage released: Write(writer, released, ProtocolJsonContext.Default.ReleasedMessage); break;
                case DeviceAddedMessage added: Write(writer, added, ProtocolJsonContext.Default.DeviceAddedMessage); break;
                case DeviceRemovedMessage removed: Write(writer, removed, ProtocolJsonContext.Default.DeviceRemovedMessage); break;
                case DeviceChangedMessage changed: Write(writer, changed, ProtocolJsonContext.Default.DeviceChangedMessage); break;
                case ErrorMessage error: Write(writer, error, ProtocolJsonContext.Default.ErrorMessage); break;
                default: throw new ArgumentException($"The message type {message.GetType().Name} isn't part of the protocol.", nameof(message));
            }
        }

        buffer.GetSpan(1)[0] = (byte)'\n';
        buffer.Advance(1);
        return buffer.WrittenSpan.ToArray();
    }

    private static void Write<T>(Utf8JsonWriter writer, T message, JsonTypeInfo<T> typeInfo) => JsonSerializer.Serialize(writer, message, typeInfo);

    /// <summary>
    /// Reads the message of the specified line.
    /// </summary>
    /// <param name="line">The UTF-8 bytes of the line, without its line break.</param>
    /// <returns>The message, or <c>null</c> if its type isn't known, so it's ignored.</returns>
    /// <exception cref="ProtocolException">The line isn't a valid message (<see cref="ErrorCodes.INVALID_MESSAGE"/>).</exception>
    public static IMessage? Parse(ReadOnlySpan<byte> line)
    {
        string type = ReadType(line);
        try
        {
            return type switch
            {
                HelloMessage.TYPE => Read(line, ProtocolJsonContext.Default.HelloMessage),
                ClaimMessage.TYPE => Read(line, ProtocolJsonContext.Default.ClaimMessage),
                ReleaseMessage.TYPE => Read(line, ProtocolJsonContext.Default.ReleaseMessage),
                ColorsMessage.TYPE => Read(line, ProtocolJsonContext.Default.ColorsMessage),
                WelcomeMessage.TYPE => Read(line, ProtocolJsonContext.Default.WelcomeMessage),
                ClaimedMessage.TYPE => Read(line, ProtocolJsonContext.Default.ClaimedMessage),
                ReleasedMessage.TYPE => Read(line, ProtocolJsonContext.Default.ReleasedMessage),
                DeviceAddedMessage.TYPE => Read(line, ProtocolJsonContext.Default.DeviceAddedMessage),
                DeviceRemovedMessage.TYPE => Read(line, ProtocolJsonContext.Default.DeviceRemovedMessage),
                DeviceChangedMessage.TYPE => Read(line, ProtocolJsonContext.Default.DeviceChangedMessage),
                ErrorMessage.TYPE => Read(line, ProtocolJsonContext.Default.ErrorMessage),
                _ => null
            };
        }
        catch (JsonException ex)
        {
            throw new ProtocolException(ErrorCodes.INVALID_MESSAGE, $"The message '{type}' is invalid: {ex.Message}", type, ex);
        }
    }

    private static T Read<T>(ReadOnlySpan<byte> line, JsonTypeInfo<T> typeInfo)
        => JsonSerializer.Deserialize(line, typeInfo) ?? throw new JsonException("The message is null.");

    // the whole line is read, so a broken message of an unknown type isn't ignored either
    private static string ReadType(ReadOnlySpan<byte> line)
    {
        try
        {
            Utf8JsonReader reader = new(line, READER_OPTIONS);
            if (!reader.Read() || (reader.TokenType != JsonTokenType.StartObject))
                throw new ProtocolException(ErrorCodes.INVALID_MESSAGE, "A message has to be a JSON object.");

            string? type = null;
            while (reader.Read())
            {
                if ((reader.CurrentDepth == 1) && (reader.TokenType == JsonTokenType.PropertyName) && reader.ValueTextEquals("type"u8))
                {
                    reader.Read();
                    if (reader.TokenType != JsonTokenType.String)
                        throw new ProtocolException(ErrorCodes.INVALID_MESSAGE, "The type of a message has to be a string.");

                    type = reader.GetString();
                }
            }

            return type ?? throw new ProtocolException(ErrorCodes.INVALID_MESSAGE, "The message has no type.");
        }
        catch (JsonException ex)
        {
            throw new ProtocolException(ErrorCodes.INVALID_MESSAGE, $"The message isn't valid JSON: {ex.Message}", null, ex);
        }
    }

    #endregion
}
