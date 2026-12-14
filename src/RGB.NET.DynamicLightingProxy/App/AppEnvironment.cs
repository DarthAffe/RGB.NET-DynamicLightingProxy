using System;
using System.IO;
using System.Runtime.InteropServices;
using Windows.ApplicationModel;
using Windows.ApplicationModel.Activation;
using Windows.Storage;

namespace RGB.NET.DynamicLightingProxy.App;

/// <summary>
/// Knows how the proxy runs: as a package or not, and where its files go.
/// </summary>
internal static partial class AppEnvironment
{
    #region Constants

    private const int APPMODEL_ERROR_NO_PACKAGE = 15700;
    private const string LOG_FILE = "proxy.log";
    private const string OLD_LOG_FILE = "proxy.old.log";

    // a log that's bigger at the start is kept once as the old one
    private const long MAX_LOG_SIZE = 1024 * 1024;

    #endregion

    #region Properties & Fields

    /// <summary>
    /// Gets a value indicating whether the proxy runs as a package, which it needs for the background control of the devices.
    /// </summary>
    public static bool IsPackaged { get; } = GetIsPackaged();

    #endregion

    #region Methods

    private static unsafe bool GetIsPackaged()
    {
        uint length = 0;
        return GetCurrentPackageFullName(ref length, null) != APPMODEL_ERROR_NO_PACKAGE;
    }

    /// <summary>
    /// Gets a value indicating whether Windows started the proxy at sign-in (the startup task), not the user.
    /// </summary>
    /// <returns><c>true</c> if it was the startup task; <c>false</c> if the user started it, or if the proxy isn't a package.</returns>
    public static bool IsStartedWithWindows()
    {
        if (!IsPackaged) return false;

        try
        {
            return AppInstance.GetActivatedEventArgs()?.Kind == ActivationKind.StartupTask;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// Gets the folder of the files of the proxy. A package has its own, otherwise it's in the local app data of the user.
    /// </summary>
    /// <returns>The path of the folder, it exists.</returns>
    public static string GetDataFolder()
    {
        string folder = IsPackaged ? ApplicationData.Current.LocalFolder.Path
                                   : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RGB.NET.DynamicLightingProxy");
        Directory.CreateDirectory(folder);
        return folder;
    }

    /// <summary>
    /// Gets the path of the log. A log that grew too big is kept as the old one and a new one is started.
    /// </summary>
    /// <returns>The path of the log.</returns>
    public static string PrepareLogFile()
    {
        string folder = GetDataFolder();
        string path = Path.Combine(folder, LOG_FILE);
        try
        {
            if (File.Exists(path) && (new FileInfo(path).Length > MAX_LOG_SIZE))
                File.Move(path, Path.Combine(folder, OLD_LOG_FILE), true);
        }
        catch (IOException) { /* another proxy writes it, it stays */ }

        return path;
    }

    [LibraryImport("kernel32.dll")]
    private static unsafe partial int GetCurrentPackageFullName(ref uint length, char* name);

    #endregion
}
