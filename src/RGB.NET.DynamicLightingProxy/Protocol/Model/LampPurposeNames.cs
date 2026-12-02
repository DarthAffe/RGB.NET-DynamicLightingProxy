using System.Collections.Generic;

namespace RGB.NET.DynamicLightingProxy.Protocol;

/// <summary>
/// Contains the names of the purposes of lamps, in the order of their flags in Windows.Devices.Lights.LampPurposes.
/// </summary>
internal static class LampPurposeNames
{
    #region Constants

    /// <summary>
    /// The names by their bit in LampPurposes, starting with Control (1).
    /// </summary>
    public static readonly string[] ALL = ["control", "accent", "branding", "status", "illumination", "presentation"];

    #endregion

    #region Methods

    /// <summary>
    /// Gets the names of the flags set in the specified LampPurposes value. Flags it doesn't know are left out.
    /// </summary>
    /// <param name="purposes">The value of the LampPurposes.</param>
    /// <returns>The names of the purposes.</returns>
    public static IReadOnlyList<string> GetNames(uint purposes)
    {
        List<string> names = [];
        for (int i = 0; i < ALL.Length; i++)
            if ((purposes & (1u << i)) != 0)
                names.Add(ALL[i]);

        return names;
    }

    #endregion
}
