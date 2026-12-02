using System;
using System.Collections.Concurrent;
using System.IO.Pipes;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using RGB.NET.DynamicLightingProxy.Devices;

namespace RGB.NET.DynamicLightingProxy.Server;

/// <summary>
/// Represents the proxy's side of the protocol: it listens on the pipe and runs a session per client.
/// </summary>
internal sealed class ProxyServer : IAsyncDisposable
{
    #region Constants

    // a pipe that can't be created again isn't retried in a busy loop
    private static readonly TimeSpan ACCEPT_RETRY_DELAY = TimeSpan.FromSeconds(1);

    #endregion

    #region Properties & Fields

    private readonly ProxyServerOptions _options;
    private readonly ILogger _logger;
    private readonly DeviceHub _hub;
    private readonly CancellationTokenSource _cts = new();
    private readonly ConcurrentDictionary<ClientSession, Task> _sessions = new();

    private NamedPipeServerStream? _firstPipe;
    private Task? _acceptTask;
    private int _lastSessionId;

    #endregion

    #region Constructors

    /// <summary>
    /// Initializes a new instance of the <see cref="ProxyServer"/> class.
    /// </summary>
    /// <param name="backend">Where the devices come from. It isn't disposed with the server.</param>
    /// <param name="options">The settings.</param>
    /// <param name="logger">The logger.</param>
    public ProxyServer(ILampArrayBackend backend, ProxyServerOptions options, ILogger logger)
    {
        this._options = options;
        this._logger = logger;

        _hub = new DeviceHub(backend, options.TimeProvider, logger);
    }

    #endregion

    #region Methods

    /// <summary>
    /// Takes the pipe and starts to follow the devices and to accept clients.
    /// </summary>
    /// <exception cref="System.ComponentModel.Win32Exception">The pipe couldn't be created, usually because another process has it.</exception>
    public void Start()
    {
        if (_acceptTask != null) return;

        // created right away, so a pipe that's taken already fails the start
        _firstPipe = NamedPipeFactory.Create(_options.PipeName, true);
        _hub.Start();
        _acceptTask = Task.Run(() => AcceptAsync(_cts.Token));
        Log.Listening(_logger, _options.PipeName);
    }

    private async Task AcceptAsync(CancellationToken cancellationToken)
    {
        NamedPipeServerStream? pipe = Interlocked.Exchange(ref _firstPipe, null);
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                pipe ??= NamedPipeFactory.Create(_options.PipeName, false);
                await pipe.WaitForConnectionAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                Log.AcceptFailed(_logger, ex);

                // the next instance comes first, so no other process can take the name in between
                NamedPipeServerStream? failed = pipe;
                pipe = TryCreatePipe();
                if (failed != null)
                    await failed.DisposeAsync().ConfigureAwait(false);

                if (pipe == null)
                    await Task.Delay(ACCEPT_RETRY_DELAY, _options.TimeProvider, cancellationToken).ConfigureAwait(false);

                continue;
            }

            ClientSession session = new(Interlocked.Increment(ref _lastSessionId), pipe, _hub, _options.ProxyVersion, _options.QueueCapacity, _logger, cancellationToken);
            pipe = null;

            Task running = Task.Run(async () =>
            {
                await session.RunAsync().ConfigureAwait(false);
                _sessions.TryRemove(session, out _);
            }, CancellationToken.None);

            // a session that ended before it was added would stay
            _sessions[session] = running;
            if (running.IsCompleted)
                _sessions.TryRemove(session, out _);
        }

        if (pipe != null)
            await pipe.DisposeAsync().ConfigureAwait(false);
    }

    // null if it fails, the loop creates it again after the delay and logs why it failed
    private NamedPipeServerStream? TryCreatePipe()
    {
        try
        {
            return NamedPipeFactory.Create(_options.PipeName, false);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// Gets what the proxy does right now.
    /// </summary>
    /// <returns>The devices and the clients.</returns>
    public ProxyStatus GetStatus() => _hub.GetStatus();

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await _cts.CancelAsync().ConfigureAwait(false);

        if (_acceptTask != null)
        {
            try
            {
                await _acceptTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException) { /* stopped while it waited to retry */ }
        }

        if (_firstPipe != null)
            await _firstPipe.DisposeAsync().ConfigureAwait(false);

        await Task.WhenAll(_sessions.Values.ToArray()).ConfigureAwait(false);

        // releases the devices still claimed
        _hub.Dispose();
        _cts.Dispose();
    }

    #endregion
}
