using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Extensions.Logging;
using RGB.NET.DynamicLightingProxy.App;
using RGB.NET.DynamicLightingProxy.Server;
using Windows.ApplicationModel;
using static RGB.NET.DynamicLightingProxy.Tray.NativeMethods;

namespace RGB.NET.DynamicLightingProxy.Tray;

/// <summary>
/// Represents the icon of the proxy in the notification area, its only UI.
/// </summary>
/// <remarks>
/// It owns the message loop of the thread that calls <see cref="Run"/>. The window it needs is a hidden top-level window, since only those get
/// TaskbarCreated (the icon is added again after Explorer restarted) and the end of the session. Its name is the name of the instance, so a
/// second start finds it (<see cref="Announce"/>).
/// </remarks>
internal sealed unsafe class TrayIcon : IDisposable
{
    #region Constants

    private const string CLASS_NAME = "RGB.NET.DynamicLightingProxy.Tray";
    private const string SETTINGS_URI = "ms-settings:personalization-lighting";

    private const uint WM_TRAY = WM_APP + 1;

    // sent by a second start, it's only sent to windows of this class
    private const uint WM_ANNOUNCE = WM_APP + 2;

    private const uint ICON_ID = 1;
    private const nuint TIMER_ID = 1;
    private const uint TIMER_INTERVAL_MS = 2000;
    private const int MAX_TIP_LENGTH = 127;

    private const int COMMAND_SETTINGS = 1;
    private const int COMMAND_LOG = 2;
    private const int COMMAND_AUTOSTART = 3;
    private const int COMMAND_QUIT = 4;

    // a claimed device that isn't shown for longer probably lacks the background control
    private static readonly TimeSpan HINT_AFTER = TimeSpan.FromSeconds(5);

    #endregion

    #region Properties & Fields

    // the window procedure is static, there's one tray icon
    private static TrayIcon? _current;

    private readonly string _instanceName;
    private readonly Func<ProxyStatus> _getStatus;
    private readonly string _title;
    private readonly string _logPath;
    private readonly ILogger _logger;

    private nint _window;
    private nint _icon;
    private uint _taskbarCreatedMessage;
    private string _tip = string.Empty;
    private bool _isHintShown;

    #endregion

    #region Constructors

    /// <summary>
    /// Initializes a new instance of the <see cref="TrayIcon"/> class.
    /// </summary>
    /// <param name="instanceName">The name a second start finds the proxy by, see <see cref="Announce"/>.</param>
    /// <param name="getStatus">Gets what the proxy does right now.</param>
    /// <param name="title">The name and version of the proxy.</param>
    /// <param name="logPath">The path of the log.</param>
    /// <param name="logger">The logger.</param>
    public TrayIcon(string instanceName, Func<ProxyStatus> getStatus, string title, string logPath, ILogger logger)
    {
        this._instanceName = instanceName;
        this._getStatus = getStatus;
        this._title = title;
        this._logPath = logPath;
        this._logger = logger;
    }

    #endregion

    #region Methods

    /// <summary>
    /// Lets the tray icon of a running proxy show that it runs and where its icon is.
    /// </summary>
    /// <param name="instanceName">The name of the instance, as the running proxy got it.</param>
    /// <returns><c>true</c> if the running proxy was found; <c>false</c> if it hasn't shown its icon yet or doesn't run.</returns>
    public static bool Announce(string instanceName)
    {
        nint window;
        fixed (char* className = CLASS_NAME)
        fixed (char* windowName = instanceName)
            window = FindWindowW(className, windowName);

        return (window != 0) && PostMessageW(window, WM_ANNOUNCE, 0, 0);
    }

    /// <summary>
    /// Shows the icon and runs the message loop until <see cref="Quit"/> is called or the session ends.
    /// </summary>
    /// <param name="announce">A value indicating whether the icon shows that the proxy runs, for a start by the user.</param>
    /// <exception cref="Win32Exception">The window couldn't be created.</exception>
    public void Run(bool announce)
    {
        if (Interlocked.CompareExchange(ref _current, this, null) != null) throw new InvalidOperationException("There's a tray icon already.");

        nint instance = GetModuleHandleW(null);
        fixed (char* className = CLASS_NAME)
        fixed (char* windowName = _instanceName)
        {
            WNDCLASSEXW windowClass = new()
            {
                cbSize = (uint)sizeof(WNDCLASSEXW),
                lpfnWndProc = &WindowProc,
                hInstance = instance,
                lpszClassName = className
            };

            if (RegisterClassExW(windowClass) == 0) throw new Win32Exception();

            _window = CreateWindowExW(0, className, windowName, 0, 0, 0, 0, 0, 0, 0, instance, 0);
            if (_window == 0) throw new Win32Exception();
        }

        _taskbarCreatedMessage = RegisterWindowMessageW("TaskbarCreated");
        _icon = LoadImageW(instance, IDI_APPLICATION, IMAGE_ICON, GetSystemMetrics(SM_CXSMICON), GetSystemMetrics(SM_CYSMICON), 0);
        _tip = CreateTip(_getStatus());
        AddIcon();
        SetTimer(_window, TIMER_ID, TIMER_INTERVAL_MS, 0);
        if (announce)
            ShowRunning();

        while (GetMessageW(out MSG message, 0, 0, 0) > 0)
        {
            TranslateMessage(message);
            DispatchMessageW(message);
        }
    }

    /// <summary>
    /// Ends the message loop. It's safe to call from any thread.
    /// </summary>
    public void Quit()
    {
        if (_window != 0)
            PostMessageW(_window, WM_CLOSE, 0, 0);
    }

    [UnmanagedCallersOnly]
    private static nint WindowProc(nint window, uint message, nint wParam, nint lParam)
    {
        // nothing may be thrown back into Windows
        try
        {
            TrayIcon? current = _current;
            return current != null ? current.Handle(window, message, wParam, lParam) : DefWindowProcW(window, message, wParam, lParam);
        }
        catch (Exception ex)
        {
            if (_current != null)
                Log.TrayFailed(_current._logger, ex);

            return 0;
        }
    }

    private nint Handle(nint window, uint message, nint wParam, nint lParam)
    {
        switch (message)
        {
            case WM_TRAY:
                uint trayEvent = (uint)(lParam & 0xFFFF);
                if (trayEvent is WM_RBUTTONUP or WM_LBUTTONUP)
                    ShowMenu();
                else if (trayEvent == NIN_BALLOONUSERCLICK)
                    Open(SETTINGS_URI);

                return 0;

            case WM_TIMER:
                Update();
                return 0;

            case WM_ANNOUNCE:
                ShowRunning();
                return 0;

            case WM_QUERYENDSESSION:
                return 1;

            case WM_ENDSESSION:
                // the session ends, the proxy has to stop before its process is ended
                if (wParam != 0)
                    DestroyWindow(window);

                return 0;

            case WM_CLOSE:
                DestroyWindow(window);
                return 0;

            case WM_DESTROY:
                KillTimer(window, TIMER_ID);
                RemoveIcon();
                _window = 0;
                PostQuitMessage(0);
                return 0;
        }

        if ((message == _taskbarCreatedMessage) && (message != 0))
        {
            AddIcon();
            return 0;
        }

        return DefWindowProcW(window, message, wParam, lParam);
    }

    private void Update()
    {
        ProxyStatus status = _getStatus();

        string tip = CreateTip(status);
        if (tip != _tip)
        {
            _tip = tip;
            NOTIFYICONDATAW data = CreateData(NIF_TIP);
            SetText(data.szTip, 128, _tip);
            Shell_NotifyIconW(NIM_MODIFY, data);
        }

        if (!_isHintShown && status.Devices.Any(d => d.UnavailableFor >= HINT_AFTER))
        {
            _isHintShown = true;
            ShowHint("A device isn't shown",
                     "A device stays unavailable. If no app in the foreground uses it, pick RGB.NET under 'Background light control' in the Dynamic Lighting settings. Click to open them.");
        }
    }

    private string CreateTip(ProxyStatus status)
    {
        string tip = $"{_title}{Environment.NewLine}{Count(status.Devices.Count, "device")}, {Count(status.Clients.Count, "client")}";
        return tip.Length <= MAX_TIP_LENGTH ? tip : tip[..MAX_TIP_LENGTH];
    }

    private static string Count(int count, string name) => count == 1 ? $"1 {name}" : $"{count} {name}s";

    private void ShowMenu()
    {
        ProxyStatus status = _getStatus();
        StartupTaskState? autostart = Autostart.GetState();

        nint menu = CreatePopupMenu();
        try
        {
            AppendMenuW(menu, MF_STRING | MF_GRAYED, 0, Escape(_title));
            AppendMenuW(menu, MF_SEPARATOR, 0, null);

            if (status.Devices.Count == 0)
                AppendMenuW(menu, MF_STRING | MF_GRAYED, 0, "No Dynamic Lighting devices");

            foreach (DeviceStatus device in status.Devices)
                AppendMenuW(menu, MF_STRING | MF_GRAYED, 0, Escape($"{device.Name}: {DescribeState(device)}"));

            AppendMenuW(menu, MF_STRING | MF_GRAYED, 0, Escape(status.Clients.Count == 0 ? "No apps connected" : $"Connected: {string.Join(", ", status.Clients)}"));
            AppendMenuW(menu, MF_SEPARATOR, 0, null);

            AppendMenuW(menu, MF_STRING, COMMAND_SETTINGS, "Open Dynamic Lighting settings");
            AppendMenuW(menu, MF_STRING, COMMAND_LOG, "Open log");
            if (autostart != null)
            {
                bool isEnabled = autostart is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy;
                bool canChange = autostart is StartupTaskState.Enabled or StartupTaskState.Disabled;
                AppendMenuW(menu, MF_STRING | (isEnabled ? MF_CHECKED : 0) | (canChange ? 0 : MF_GRAYED), COMMAND_AUTOSTART,
                            canChange ? "Start with Windows" : "Start with Windows (set in the Windows settings)");
            }

            AppendMenuW(menu, MF_SEPARATOR, 0, null);
            AppendMenuW(menu, MF_STRING, COMMAND_QUIT, "Quit");

            GetCursorPos(out POINT point);

            // without it the menu doesn't close when clicking elsewhere
            SetForegroundWindow(_window);
            int command = TrackPopupMenuEx(menu, TPM_RETURNCMD | TPM_RIGHTBUTTON | TPM_NONOTIFY, point.X, point.Y, _window, 0);
            PostMessageW(_window, WM_NULL, 0, 0);

            switch (command)
            {
                case COMMAND_SETTINGS:
                    Open(SETTINGS_URI);
                    break;

                case COMMAND_LOG:
                    Open(_logPath);
                    break;

                case COMMAND_AUTOSTART:
                    Autostart.SetEnabled(autostart is not (StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy));
                    break;

                case COMMAND_QUIT:
                    Quit();
                    break;
            }
        }
        finally
        {
            DestroyMenu(menu);
        }
    }

    private static string DescribeState(DeviceStatus device)
    {
        if (device.Owner == null) return "not claimed";

        return device.IsAvailable == false ? $"claimed by {device.Owner}, not shown" : $"claimed by {device.Owner}";
    }

    // '&' marks the shortcut of a menu item
    private static string Escape(string text) => text.Replace("&", "&&", StringComparison.Ordinal);

    private void Open(string target)
    {
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex)
        {
            Log.OpenFailed(_logger, ex, target);
        }
    }

    // the icon of a new app is hidden in the overflow of the notification area, without this a start from the start menu shows nothing
    private void ShowRunning()
        => ShowHint("RGB.NET Dynamic Lighting Proxy is running",
                    "Its icon is in the notification area (behind the arrow if it's hidden). If you haven't yet, pick RGB.NET under 'Background light control' in the Dynamic Lighting settings. Click to open them.");

    // clicking it opens the Dynamic Lighting settings (NIN_BALLOONUSERCLICK)
    private void ShowHint(string title, string text)
    {
        NOTIFYICONDATAW data = CreateData(NIF_INFO);
        SetText(data.szInfoTitle, 64, title);
        SetText(data.szInfo, 256, text);
        data.dwInfoFlags = NIIF_INFO;
        if (!Shell_NotifyIconW(NIM_MODIFY, data))
            Log.HintNotShown(_logger, title);
    }

    private void AddIcon()
    {
        NOTIFYICONDATAW data = CreateData(NIF_MESSAGE | NIF_ICON | NIF_TIP);
        data.uCallbackMessage = WM_TRAY;
        data.hIcon = _icon != 0 ? _icon : LoadIconW(0, IDI_APPLICATION);
        SetText(data.szTip, 128, _tip);

        if (!Shell_NotifyIconW(NIM_ADD, data))
            Log.TrayIconNotAdded(_logger);
    }

    private void RemoveIcon()
    {
        NOTIFYICONDATAW data = CreateData(0);
        Shell_NotifyIconW(NIM_DELETE, data);
    }

    private NOTIFYICONDATAW CreateData(uint flags)
        => new()
        {
            cbSize = (uint)sizeof(NOTIFYICONDATAW),
            hWnd = _window,
            uID = ICON_ID,
            uFlags = flags
        };

    private static void SetText(char* buffer, int capacity, string text)
    {
        int length = Math.Min(text.Length, capacity - 1);
        text.AsSpan(0, length).CopyTo(new Span<char>(buffer, capacity));
        buffer[length] = '\0';
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_window != 0)
        {
            DestroyWindow(_window);
            _window = 0;
        }

        if (_icon != 0)
        {
            DestroyIcon(_icon);
            _icon = 0;
        }

        Interlocked.CompareExchange(ref _current, null, this);
    }

    #endregion
}
