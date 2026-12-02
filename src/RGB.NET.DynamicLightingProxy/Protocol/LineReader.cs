using System;
using System.Buffers;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace RGB.NET.DynamicLightingProxy.Protocol;

/// <summary>
/// Reads the lines of a stream, one message each.
/// </summary>
/// <remarks>
/// Lines end with '\n', a '\r' before it is dropped, empty lines are skipped. The buffer is pooled and grows up to the maximum length of a line.
/// </remarks>
internal sealed class LineReader : IDisposable
{
    #region Constants

    private const int INITIAL_SIZE = 4096;

    #endregion

    #region Properties & Fields

    private readonly Stream _stream;
    private readonly int _maxLength;

    private byte[] _buffer;
    private int _start;
    private int _end;

    #endregion

    #region Constructors

    /// <summary>
    /// Initializes a new instance of the <see cref="LineReader"/> class.
    /// </summary>
    /// <param name="stream">The stream to read from.</param>
    /// <param name="maxLength">The maximum length of a line in bytes, without its line break.</param>
    public LineReader(Stream stream, int maxLength = ProtocolConstants.MAX_LINE_LENGTH)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxLength);

        this._stream = stream;
        this._maxLength = maxLength;
        this._buffer = ArrayPool<byte>.Shared.Rent(Math.Min(INITIAL_SIZE, maxLength + 2));
    }

    #endregion

    #region Methods

    /// <summary>
    /// Reads the next line that isn't empty.
    /// </summary>
    /// <param name="cancellationToken">The token to cancel the read.</param>
    /// <returns>The line without its line break, valid until the next read; <c>null</c> once the stream ended. A line the stream ended in is dropped.</returns>
    /// <exception cref="ProtocolException">The line is longer than allowed (<see cref="ErrorCodes.MESSAGE_TOO_LONG"/>).</exception>
    public async ValueTask<ReadOnlyMemory<byte>?> ReadLineAsync(CancellationToken cancellationToken = default)
    {
        while (true)
        {
            int newline = _buffer.AsSpan(_start, _end - _start).IndexOf((byte)'\n');
            if (newline >= 0)
            {
                int lineStart = _start;
                int lineEnd = _start + newline;
                _start = lineEnd + 1;

                if ((lineEnd > lineStart) && (_buffer[lineEnd - 1] == (byte)'\r'))
                    lineEnd--;

                if ((lineEnd - lineStart) > _maxLength) throw CreateTooLongException();
                if (lineEnd == lineStart) continue;

                return new ReadOnlyMemory<byte>(_buffer, lineStart, lineEnd - lineStart);
            }

            // there's still a '\r' to come at most
            if ((_end - _start) > (_maxLength + 1)) throw CreateTooLongException();

            MakeRoom();

            int read = await _stream.ReadAsync(_buffer.AsMemory(_end), cancellationToken).ConfigureAwait(false);
            if (read == 0) return null;

            _end += read;
        }
    }

    // moves what's left to the start and grows the buffer if it's full
    private void MakeRoom()
    {
        if (_start > 0)
        {
            _buffer.AsSpan(_start, _end - _start).CopyTo(_buffer);
            _end -= _start;
            _start = 0;
        }

        if (_end < _buffer.Length) return;

        byte[] buffer = ArrayPool<byte>.Shared.Rent(Math.Min(_buffer.Length * 2, _maxLength + 2));
        _buffer.AsSpan(0, _end).CopyTo(buffer);
        ArrayPool<byte>.Shared.Return(_buffer);
        _buffer = buffer;
    }

    private ProtocolException CreateTooLongException() => new(ErrorCodes.MESSAGE_TOO_LONG, $"A message is longer than {_maxLength} bytes.");

    /// <inheritdoc />
    public void Dispose()
    {
        if (_buffer.Length == 0) return;

        ArrayPool<byte>.Shared.Return(_buffer);
        _buffer = [];
        _start = 0;
        _end = 0;
    }

    #endregion
}
