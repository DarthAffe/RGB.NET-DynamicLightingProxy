using System;
using System.Collections.Generic;
using RGB.NET.DynamicLightingProxy.Protocol;

namespace RGB.NET.DynamicLightingProxy.Devices;

/// <summary>
/// Contains the devices the simulation starts with.
/// </summary>
internal static class SimulatedDevices
{
    #region Constants

    private const double KEY_PITCH = 19;
    private const double STRIP_PITCH = 1000.0 / 60; // 60 LEDs per meter

    // the letters and digits of a US keyboard by row: usage and virtual key
    private static readonly (int usage, char key)[][] KEY_ROWS =
    [
        [(0x1E, '1'), (0x1F, '2'), (0x20, '3'), (0x21, '4'), (0x22, '5'), (0x23, '6'), (0x24, '7'), (0x25, '8'), (0x26, '9'), (0x27, '0')],
        [(0x14, 'Q'), (0x1A, 'W'), (0x08, 'E'), (0x15, 'R'), (0x17, 'T'), (0x1C, 'Y'), (0x18, 'U'), (0x0C, 'I'), (0x12, 'O'), (0x13, 'P')],
        [(0x04, 'A'), (0x16, 'S'), (0x07, 'D'), (0x09, 'F'), (0x0A, 'G'), (0x0B, 'H'), (0x0D, 'J'), (0x0E, 'K'), (0x0F, 'L')],
        [(0x1D, 'Z'), (0x1B, 'X'), (0x06, 'C'), (0x19, 'V'), (0x05, 'B'), (0x11, 'N'), (0x10, 'M')]
    ];

    #endregion

    #region Methods

    /// <summary>
    /// Creates a keyboard with the letters and digits of a US keyboard and a white status lamp that can only be dimmed (Windows reports 0 levels for those).
    /// </summary>
    /// <returns>The description, without a handle.</returns>
    public static LampArrayDescription CreateKeyboard()
    {
        List<LampInfo> lamps = [];
        for (int row = 0; row < KEY_ROWS.Length; row++)
            for (int column = 0; column < KEY_ROWS[row].Length; column++)
            {
                (int usage, char key) = KEY_ROWS[row][column];
                lamps.Add(CreateLamp((column * KEY_PITCH) + (row * KEY_PITCH / 4) + (KEY_PITCH / 2), (row * KEY_PITCH) + (KEY_PITCH / 2), "control", key, usage));
            }

        lamps.Add(CreateLamp(KEY_PITCH / 2, (KEY_ROWS.Length * KEY_PITCH) + (KEY_PITCH / 2), "status", 0, 0) with
        {
            Levels = new LampLevels { Red = 0, Green = 0, Blue = 0, Intensity = 0 },
            FixedColor = "FFFFFF"
        });

        return new LampArrayDescription
        {
            Handle = 0,
            Id = "simulated:keyboard",
            Name = "Simulated keyboard",
            VendorId = 0,
            ProductId = 0,
            Version = 1,
            Kind = "keyboard",
            Size = new DeviceSize { Width = 11 * KEY_PITCH, Height = (KEY_ROWS.Length + 1) * KEY_PITCH, Depth = 30 },
            MinUpdateInterval = TimeSpan.FromMilliseconds(10),
            Lamps = lamps
        };
    }

    /// <summary>
    /// Creates a strip of 30 lamps, half a meter long.
    /// </summary>
    /// <returns>The description, without a handle.</returns>
    public static LampArrayDescription CreateStrip()
    {
        List<LampInfo> lamps = [];
        for (int i = 0; i < 30; i++)
            lamps.Add(CreateLamp(Math.Round((i * STRIP_PITCH) + (STRIP_PITCH / 2), 3), 5, "accent", 0, 0));

        return new LampArrayDescription
        {
            Handle = 0,
            Id = "simulated:strip",
            Name = "Simulated strip",
            VendorId = 0,
            ProductId = 0,
            Version = 1,
            Kind = "chassis",
            Size = new DeviceSize { Width = 500, Height = 10, Depth = 2 },
            MinUpdateInterval = TimeSpan.FromMilliseconds(16),
            Lamps = lamps
        };
    }

    private static LampInfo CreateLamp(double x, double y, string purpose, int virtualKey, int usage)
        => new()
        {
            X = x,
            Y = y,
            Z = 0,
            Purposes = [purpose],
            Levels = new LampLevels { Red = 255, Green = 255, Blue = 255, Intensity = 1 },
            FixedColor = null,
            Latency = 1,
            VirtualKey = virtualKey,
            Usage = usage
        };

    #endregion
}
