using System;
using System.Buffers;

namespace RGB.NET.DynamicLightingProxy.Protocol;

/// <summary>
/// Converts the colors of the protocol (RRGGBB in hexadecimal) from and to bytes.
/// </summary>
internal static class HexColors
{
    #region Methods

    /// <summary>
    /// Reads the specified hexadecimal colors into the specified bytes, three per color.
    /// </summary>
    /// <param name="hex">The colors, both cases are accepted.</param>
    /// <param name="rgb">The bytes, red, green and blue of each color. The text has to fill them exactly.</param>
    /// <returns><c>true</c> if the colors were read; <c>false</c> if the text isn't hexadecimal or doesn't fit the bytes.</returns>
    public static bool TryDecode(ReadOnlySpan<char> hex, Span<byte> rgb)
    {
        if (hex.Length != (rgb.Length * 2)) return false;

        return (Convert.FromHexString(hex, rgb, out _, out int written) == OperationStatus.Done) && (written == rgb.Length);
    }

    /// <summary>
    /// Writes the specified bytes as hexadecimal colors in upper case.
    /// </summary>
    /// <param name="rgb">The bytes, red, green and blue of each color.</param>
    /// <returns>The colors.</returns>
    public static string Encode(ReadOnlySpan<byte> rgb) => Convert.ToHexString(rgb);

    /// <summary>
    /// Writes the specified color as RRGGBB in upper case.
    /// </summary>
    /// <param name="r">The red channel.</param>
    /// <param name="g">The green channel.</param>
    /// <param name="b">The blue channel.</param>
    /// <returns>The color.</returns>
    public static string Encode(byte r, byte g, byte b) => Encode([r, g, b]);

    #endregion
}
