using System;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RGB.NET.DynamicLightingProxy.Protocol;
using RGB.NET.DynamicLightingProxy.Tests.Protocol;

namespace RGB.NET.DynamicLightingProxy.Tests.Server;

/// <summary>
/// A client of the proxy, like another app would write it. Every message it gets is checked against the schema.
/// </summary>
internal sealed class TestClient : IAsyncDisposable
{
    #region Constants

    public static readonly TimeSpan TIMEOUT = TimeSpan.FromSeconds(5);

    #endregion

    #region Properties & Fields

    private readonly NamedPipeClientStream _pipe;
    private readonly LineReader _reader;

    #endregion

    #region Constructors

    private TestClient(NamedPipeClientStream pipe)
    {
        this._pipe = pipe;
        _reader = new LineReader(pipe);
    }

    #endregion

    #region Methods

    public static async Task<TestClient> ConnectAsync(string pipeName)
    {
        NamedPipeClientStream pipe = new(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        await pipe.ConnectAsync((int)TIMEOUT.TotalMilliseconds);
        return new TestClient(pipe);
    }

    /// <summary>
    /// Connects and says hello.
    /// </summary>
    public static async Task<(TestClient client, WelcomeMessage welcome)> JoinAsync(string pipeName, string name)
    {
        TestClient client = await ConnectAsync(pipeName);
        await client.SendAsync(new HelloMessage { Protocol = 1, Client = name });
        return (client, await client.ReceiveAsync<WelcomeMessage>());
    }

    public async Task SendAsync(string line)
    {
        await _pipe.WriteAsync(Encoding.UTF8.GetBytes(line + "\n"));
        await _pipe.FlushAsync();
    }

    public async Task SendAsync(IClientMessage message)
    {
        await _pipe.WriteAsync(MessageSerializer.Serialize(message));
        await _pipe.FlushAsync();
    }

    public async Task<IProxyMessage> ReceiveAsync()
    {
        using CancellationTokenSource timeout = new(TIMEOUT);
        ReadOnlyMemory<byte>? line = await _reader.ReadLineAsync(timeout.Token);
        Assert.IsNotNull(line, "The proxy closed the connection.");

        string text = Encoding.UTF8.GetString(line.Value.Span);
        ProtocolSchema.AssertValid(text);
        return MessageSerializer.Parse(line.Value.Span) as IProxyMessage ?? throw new AssertFailedException($"Not a message of the proxy: {text}");
    }

    public async Task<T> ReceiveAsync<T>()
        where T : IProxyMessage
    {
        IProxyMessage message = await ReceiveAsync();
        return message is T typed ? typed : throw new AssertFailedException($"Expected {typeof(T).Name}, got {message}.");
    }

    public async Task<ErrorMessage> ReceiveErrorAsync(string code)
    {
        ErrorMessage error = await ReceiveAsync<ErrorMessage>();
        Assert.AreEqual(code, error.Code, error.Message);
        return error;
    }

    /// <summary>
    /// Fails if a message comes within the specified time.
    /// </summary>
    public async Task AssertNothingAsync(TimeSpan time)
    {
        using CancellationTokenSource timeout = new(time);
        try
        {
            ReadOnlyMemory<byte>? line = await _reader.ReadLineAsync(timeout.Token);
            Assert.Fail(line == null ? "The proxy closed the connection." : $"Unexpected message: {Encoding.UTF8.GetString(line.Value.Span)}");
        }
        catch (OperationCanceledException) { }
    }

    /// <summary>
    /// Reads until the proxy closes the connection and returns the number of messages that came before.
    /// </summary>
    public async Task<int> ReadToEndAsync()
    {
        using CancellationTokenSource timeout = new(TIMEOUT);
        int count = 0;
        while (await _reader.ReadLineAsync(timeout.Token) != null)
            count++;

        return count;
    }

    public async ValueTask DisposeAsync()
    {
        _reader.Dispose();
        await _pipe.DisposeAsync();
    }

    #endregion
}
