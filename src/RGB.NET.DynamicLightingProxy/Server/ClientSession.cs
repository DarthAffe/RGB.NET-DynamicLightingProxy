using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using RGB.NET.DynamicLightingProxy.Protocol;

namespace RGB.NET.DynamicLightingProxy.Server;

/// <summary>
/// Represents the connection of one client.
/// </summary>
/// <remarks>
/// The requests of a client are handled one after another. What the proxy sends goes through a queue to a task of its own, so events never wait
/// for a slow client. A client whose queue is full doesn't read and is disconnected.
/// </remarks>
internal sealed class ClientSession
{
    #region Constants

    // the time the messages before a close get to leave
    private static readonly TimeSpan FLUSH_TIMEOUT = TimeSpan.FromSeconds(1);

    // for a hello with a name that's empty once it's cleaned
    private const string UNNAMED = "unnamed";

    #endregion

    #region Properties & Fields

    private readonly Stream _stream;
    private readonly DeviceHub _hub;
    private readonly string _proxyVersion;
    private readonly ILogger _logger;
    private readonly Channel<byte[]> _queue;
    private readonly CancellationTokenSource _cts;

    private byte[] _colors = [];
    private bool _hasJoined;

    /// <summary>
    /// Gets the number of the session, for the log.
    /// </summary>
    public int Id { get; }

    /// <summary>
    /// Gets the name the client sent with its hello, empty before.
    /// </summary>
    public string ClientName { get; private set; } = string.Empty;

    #endregion

    #region Constructors

    /// <summary>
    /// Initializes a new instance of the <see cref="ClientSession"/> class.
    /// </summary>
    /// <param name="id">The number of the session, for the log.</param>
    /// <param name="stream">The connected pipe. It's disposed with the session.</param>
    /// <param name="hub">The devices.</param>
    /// <param name="proxyVersion">The version of the proxy for the welcome.</param>
    /// <param name="queueCapacity">The number of messages that may wait for the client.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="cancellationToken">The token that ends the session.</param>
    public ClientSession(int id, Stream stream, DeviceHub hub, string proxyVersion, int queueCapacity, ILogger logger, CancellationToken cancellationToken)
    {
        this.Id = id;
        this._stream = stream;
        this._hub = hub;
        this._proxyVersion = proxyVersion;
        this._logger = logger;

        _queue = Channel.CreateBounded<byte[]>(new BoundedChannelOptions(queueCapacity) { SingleReader = true, FullMode = BoundedChannelFullMode.Wait });
        _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
    }

    #endregion

    #region Methods

    /// <summary>
    /// Runs the session until the client disconnects, breaks the protocol or the proxy stops.
    /// </summary>
    public async Task RunAsync()
    {
        CancellationToken cancellationToken = _cts.Token;
        Task writing = WriteAsync(cancellationToken);
        try
        {
            using LineReader reader = new(_stream);
            while (await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false) is ReadOnlyMemory<byte> line)
                if (!await HandleAsync(line).ConfigureAwait(false))
                    break;
        }
        catch (ProtocolException ex)
        {
            // a line that's too long can't be skipped
            Log.InvalidMessage(_logger, Id, ex.Code, ex.Message);
            Send(new ErrorMessage { Code = ex.Code, Message = ex.Message });
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException or ObjectDisposedException)
        {
            // the client left, or the proxy stops
        }
        catch (Exception ex)
        {
            Log.SessionFailed(_logger, ex, Id);
        }
        finally
        {
            if (_hasJoined)
                _hub.Leave(this);

            // what's queued still leaves, unless the client doesn't take it
            _queue.Writer.TryComplete();
            try
            {
                await writing.WaitAsync(FLUSH_TIMEOUT, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception) { /* it's closed anyway */ }

            await _cts.CancelAsync().ConfigureAwait(false);
            await _stream.DisposeAsync().ConfigureAwait(false);
            _cts.Dispose();
            Log.SessionEnded(_logger, Id);
        }
    }

    // false closes the connection
    private async ValueTask<bool> HandleAsync(ReadOnlyMemory<byte> line)
    {
        IMessage? message;
        try
        {
            message = MessageSerializer.Parse(line.Span);
        }
        catch (ProtocolException ex)
        {
            Log.InvalidMessage(_logger, Id, ex.Code, ex.Message);
            if (!_hasJoined)
                return Close(ErrorCodes.HELLO_REQUIRED, "The first message has to be hello.");

            Send(new ErrorMessage { Code = ex.Code, Message = ex.Message, Request = ex.Request });
            return true;
        }

        if (!_hasJoined)
            return Join(message);

        switch (message)
        {
            case ClaimMessage claim:
                await _hub.ClaimAsync(this, claim.Device, _cts.Token).ConfigureAwait(false);
                break;

            case ReleaseMessage release:
                _hub.Release(this, release.Device);
                break;

            case ColorsMessage colors:
                _hub.SetColors(this, colors, ref _colors);
                break;

            case HelloMessage:
                Send(new ErrorMessage { Code = ErrorCodes.INVALID_MESSAGE, Message = "hello was sent already.", Request = HelloMessage.TYPE });
                break;

            // types it doesn't know, and the ones only the proxy sends, are ignored
        }

        return true;
    }

    private bool Join(IMessage? message)
    {
        if (message is not HelloMessage hello)
            return Close(ErrorCodes.HELLO_REQUIRED, "The first message has to be hello.");

        if (hello.Protocol != ProtocolConstants.VERSION)
        {
            Send(new ErrorMessage
            {
                Code = ErrorCodes.UNSUPPORTED_PROTOCOL,
                Message = $"The proxy speaks protocol {ProtocolConstants.VERSION}.",
                Supported = [ProtocolConstants.VERSION]
            });
            return false;
        }

        ClientName = CleanName(hello.Client);
        _hasJoined = true;
        Log.ClientJoined(_logger, Id, ClientName, hello.Protocol);
        _hub.Join(this, _proxyVersion);
        return true;
    }

    // the name goes into the messages to every client, the tray and the log
    private static string CleanName(string name)
    {
        StringBuilder cleaned = new(Math.Min(name.Length, ProtocolConstants.MAX_CLIENT_NAME_LENGTH));
        foreach (char c in name.AsSpan().Trim())
        {
            if (char.IsControl(c)) continue;

            // a surrogate pair isn't split
            if ((cleaned.Length == ProtocolConstants.MAX_CLIENT_NAME_LENGTH) || ((cleaned.Length == (ProtocolConstants.MAX_CLIENT_NAME_LENGTH - 1)) && char.IsHighSurrogate(c)))
                break;

            cleaned.Append(c);
        }

        return cleaned.Length == 0 ? UNNAMED : cleaned.ToString().TrimEnd();
    }

    private bool Close(string code, string message)
    {
        Send(new ErrorMessage { Code = code, Message = message });
        return false;
    }

    /// <summary>
    /// Queues the specified message for the client. If the queue is full, the client is disconnected.
    /// </summary>
    /// <param name="message">The message.</param>
    public void Send(IProxyMessage message)
    {
        if (_queue.Writer.TryWrite(MessageSerializer.Serialize(message))) return;

        // a completed queue belongs to a session that's closing anyway
        if (_cts.IsCancellationRequested || !_queue.Writer.TryComplete()) return;

        Log.ClientTooSlow(_logger, Id);
        try
        {
            _cts.Cancel();
        }
        catch (ObjectDisposedException) { /* it ended already */ }
    }

    private async Task WriteAsync(CancellationToken cancellationToken)
    {
        try
        {
            await foreach (byte[] line in _queue.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
                await _stream.WriteAsync(line, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException or ObjectDisposedException)
        {
            // the client left
            await _cts.CancelAsync().ConfigureAwait(false);
        }
    }

    #endregion
}
