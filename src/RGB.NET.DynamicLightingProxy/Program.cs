using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Windows.ApplicationModel;
using Windows.Devices.Enumeration;
using Windows.Devices.Lights;
using Windows.UI;

namespace RGB.NET.DynamicLightingProxy;

// Prototype: checks if a packaged app with the lighting extension keeps control over LampArrays while it runs in the background.
// It cycles all LampArrays through red, green and blue until it gets a color over the pipe.
// Pipe commands (one line): status | color <r> <g> <b> | cycle | quit
internal static class Program
{
    #region Constants

    private const string PIPE_NAME = "RGB.NET.DynamicLightingProxy";
    private static readonly TimeSpan CYCLE_INTERVAL = TimeSpan.FromSeconds(2);
    private static readonly Color[] CYCLE = [Color.FromArgb(255, 255, 0, 0), Color.FromArgb(255, 0, 255, 0), Color.FromArgb(255, 0, 0, 255)];

    #endregion

    #region Properties & Fields

    private static readonly Lock _lock = new();
    private static readonly Dictionary<string, LampArray> _lampArrays = [];
    private static readonly List<string> _log = [];
    private static readonly CancellationTokenSource _quit = new();
    private static readonly string _logFile = Path.Combine(Path.GetTempPath(), "RGB.NET.DynamicLightingProxy.log");

    private static Color _color = CYCLE[0];
    private static bool _cycle = true;
    private static int _cycleIndex;

    #endregion

    #region Methods

    private static async Task Main()
    {
        Log($"Started, package: {GetPackageName()}, log: {_logFile}");

        DeviceWatcher watcher = DeviceInformation.CreateWatcher(LampArray.GetDeviceSelector());
        watcher.Added += (_, info) => Task.Run(() => AddAsync(info));
        watcher.Removed += (_, update) => Remove(update.Id);
        watcher.EnumerationCompleted += (_, _) => Log("Enumeration completed");
        watcher.Start();

        Task pipe = Task.Run(() => ServePipeAsync(_quit.Token));

        try
        {
            while (!_quit.IsCancellationRequested)
            {
                lock (_lock)
                    if (_cycle)
                    {
                        _cycleIndex = (_cycleIndex + 1) % CYCLE.Length;
                        _color = CYCLE[_cycleIndex];
                    }

                ApplyColor();
                await Task.Delay(CYCLE_INTERVAL, _quit.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) { }

        watcher.Stop();
        Log("Stopped");
        await pipe.ConfigureAwait(false);
    }

    private static async Task AddAsync(DeviceInformation info)
    {
        try
        {
            LampArray? lampArray = await LampArray.FromIdAsync(info.Id);
            if (lampArray == null)
            {
                Log($"FromIdAsync returned null for {info.Name}");
                return;
            }

            lampArray.AvailabilityChanged += (sender, _) => Log($"Availability of {info.Name} changed: {sender.IsAvailable}");
            lock (_lock)
                _lampArrays[info.Id] = lampArray;

            Log($"Added {info.Name}: {lampArray.LampCount} lamps, {lampArray.LampArrayKind}, {lampArray.HardwareVendorId:X4}:{lampArray.HardwareProductId:X4}, enabled {lampArray.IsEnabled}, available {lampArray.IsAvailable}");
            ApplyColor();
        }
        catch (Exception ex)
        {
            Log($"Adding {info.Name} failed: {ex}");
        }
    }

    private static void Remove(string id)
    {
        lock (_lock)
            _lampArrays.Remove(id);

        Log($"Removed {id}");
    }

    private static void ApplyColor()
    {
        lock (_lock)
            foreach (LampArray lampArray in _lampArrays.Values)
            {
                try
                {
                    lampArray.SetColor(_color);
                }
                catch (Exception ex)
                {
                    Log($"SetColor failed: {ex.Message}");
                }
            }
    }

    private static async Task ServePipeAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await using NamedPipeServerStream server = new(PIPE_NAME, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                await server.WaitForConnectionAsync(cancellationToken).ConfigureAwait(false);

                using StreamReader reader = new(server, Encoding.UTF8, leaveOpen: true);
                await using StreamWriter writer = new(server, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };

                string? command = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
                await writer.WriteAsync(Handle(command ?? string.Empty)).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                Log($"Pipe failed: {ex.Message}");
            }
        }
    }

    private static string Handle(string command)
    {
        string[] parts = command.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        switch (parts.FirstOrDefault()?.ToLowerInvariant())
        {
            case "status":
                lock (_lock)
                {
                    StringBuilder status = new();
                    foreach (LampArray lampArray in _lampArrays.Values)
                        status.AppendLine(CultureInfo.InvariantCulture, $"{lampArray.HardwareVendorId:X4}:{lampArray.HardwareProductId:X4} {lampArray.LampCount} lamps, enabled {lampArray.IsEnabled}, available {lampArray.IsAvailable}, connected {lampArray.IsConnected}");

                    status.AppendLine(CultureInfo.InvariantCulture, $"color {_color.R} {_color.G} {_color.B}, cycling {_cycle}");
                    status.AppendLine("--- log ---");
                    foreach (string line in _log)
                        status.AppendLine(line);

                    return status.ToString();
                }

            case "color" when (parts.Length == 4) && byte.TryParse(parts[1], out byte r) && byte.TryParse(parts[2], out byte g) && byte.TryParse(parts[3], out byte b):
                lock (_lock)
                {
                    _color = Color.FromArgb(255, r, g, b);
                    _cycle = false;
                }

                ApplyColor();
                Log($"Color set over the pipe: {r} {g} {b}");
                return "ok\n";

            case "cycle":
                lock (_lock)
                    _cycle = true;

                return "ok\n";

            case "quit":
                _quit.Cancel();
                return "ok\n";

            default:
                return $"unknown command '{command}'\n";
        }
    }

    private static string GetPackageName()
    {
        try
        {
            return Package.Current.Id.FullName;
        }
        catch (Exception)
        {
            return "none (not packaged)";
        }
    }

    private static void Log(string message)
    {
        string line = $"{DateTime.Now:HH:mm:ss.fff} {message}";
        lock (_lock)
        {
            _log.Add(line);
            if (_log.Count > 200)
                _log.RemoveAt(0);
        }

        try
        {
            File.AppendAllText(_logFile, line + Environment.NewLine);
        }
        catch (IOException) { }
    }

    #endregion
}
