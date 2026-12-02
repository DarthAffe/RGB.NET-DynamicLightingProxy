using System;
using System.Globalization;
using System.IO;
using System.Threading;
using Microsoft.Extensions.Logging;

namespace RGB.NET.DynamicLightingProxy.Logging;

/// <summary>
/// Represents a logger that appends to a text file, one line per entry.
/// </summary>
internal sealed class FileLogger : ILogger, IDisposable
{
    #region Properties & Fields

    private readonly Lock _lock = new();
    private readonly LogLevel _minimumLevel;
    private StreamWriter? _writer;

    /// <summary>
    /// Gets the path of the file.
    /// </summary>
    public string Path { get; }

    #endregion

    #region Constructors

    /// <summary>
    /// Initializes a new instance of the <see cref="FileLogger"/> class.
    /// </summary>
    /// <param name="path">The path of the file. It's created if it doesn't exist.</param>
    /// <param name="minimumLevel">The lowest level that's written.</param>
    public FileLogger(string path, LogLevel minimumLevel = LogLevel.Information)
    {
        this.Path = path;
        this._minimumLevel = minimumLevel;

        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
            _writer = new StreamWriter(new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete)) { AutoFlush = true };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // without a log the proxy still works
            _writer = null;
        }
    }

    #endregion

    #region Methods

    /// <inheritdoc />
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    /// <inheritdoc />
    public bool IsEnabled(LogLevel logLevel) => (logLevel >= _minimumLevel) && (logLevel != LogLevel.None);

    /// <inheritdoc />
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (!IsEnabled(logLevel)) return;

        string line = string.Create(CultureInfo.InvariantCulture, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {GetLevelName(logLevel)} {formatter(state, exception)}");
        if (exception != null)
            line += Environment.NewLine + exception;

        lock (_lock)
        {
            try
            {
                _writer?.WriteLine(line);
            }
            catch (IOException) { /* a full disk doesn't stop the proxy */ }
        }
    }

    private static string GetLevelName(LogLevel logLevel)
        => logLevel switch
        {
            LogLevel.Trace => "TRACE",
            LogLevel.Debug => "DEBUG",
            LogLevel.Information => "INFO ",
            LogLevel.Warning => "WARN ",
            LogLevel.Error => "ERROR",
            _ => "CRIT "
        };

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_lock)
        {
            _writer?.Dispose();
            _writer = null;
        }
    }

    #endregion
}
