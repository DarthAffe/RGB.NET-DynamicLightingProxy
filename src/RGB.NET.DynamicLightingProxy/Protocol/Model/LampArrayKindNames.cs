namespace RGB.NET.DynamicLightingProxy.Protocol;

/// <summary>
/// Contains the names of the kinds of devices, in the order of their values in Windows.Devices.Lights.LampArrayKind.
/// </summary>
internal static class LampArrayKindNames
{
    #region Constants

    /// <summary>
    /// The kind of a device that doesn't say what it is.
    /// </summary>
    public const string UNDEFINED = "undefined";

    /// <summary>
    /// The names by the value of their LampArrayKind.
    /// </summary>
    public static readonly string[] ALL = [UNDEFINED, "keyboard", "mouse", "gameController", "peripheral", "scene", "notification", "chassis", "wearable", "furniture", "art", "headset", "microphone", "speaker"];

    #endregion

    #region Methods

    /// <summary>
    /// Gets the name of the specified LampArrayKind value.
    /// </summary>
    /// <param name="kind">The value of the LampArrayKind.</param>
    /// <returns>The name, <see cref="UNDEFINED"/> for values it doesn't know.</returns>
    public static string GetName(int kind) => ((kind >= 0) && (kind < ALL.Length)) ? ALL[kind] : UNDEFINED;

    #endregion
}
