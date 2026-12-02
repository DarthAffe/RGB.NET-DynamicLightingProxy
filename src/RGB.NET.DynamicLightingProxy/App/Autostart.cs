using System;
using Windows.ApplicationModel;

namespace RGB.NET.DynamicLightingProxy.App;

/// <summary>
/// Switches the start of the proxy with Windows, the startup task of the package (see AppxManifest.xml).
/// </summary>
/// <remarks>
/// Only a package has it. The user can switch it off in the task manager or the settings, the proxy can't switch it on again then.
/// </remarks>
internal static class Autostart
{
    #region Constants

    /// <summary>
    /// The id of the startup task in the manifest.
    /// </summary>
    public const string TASK_ID = "RGBNETDynamicLightingProxy";

    #endregion

    #region Methods

    /// <summary>
    /// Gets the state of the startup task.
    /// </summary>
    /// <returns>The state, or <c>null</c> if the proxy isn't a package or the task can't be read.</returns>
    public static StartupTaskState? GetState()
    {
        if (!AppEnvironment.IsPackaged) return null;

        try
        {
            return StartupTask.GetAsync(TASK_ID).AsTask().GetAwaiter().GetResult().State;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// Switches the start with Windows.
    /// </summary>
    /// <param name="isEnabled">A value indicating whether the proxy starts with Windows.</param>
    /// <returns>The state afterwards, or <c>null</c> if the task can't be read.</returns>
    public static StartupTaskState? SetEnabled(bool isEnabled)
    {
        if (!AppEnvironment.IsPackaged) return null;

        try
        {
            StartupTask task = StartupTask.GetAsync(TASK_ID).AsTask().GetAwaiter().GetResult();
            if (isEnabled)
                return task.RequestEnableAsync().AsTask().GetAwaiter().GetResult();

            task.Disable();
            return task.State;
        }
        catch (Exception)
        {
            return null;
        }
    }

    #endregion
}
