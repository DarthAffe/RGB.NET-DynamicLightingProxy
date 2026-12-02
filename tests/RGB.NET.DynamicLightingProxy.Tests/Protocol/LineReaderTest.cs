using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RGB.NET.DynamicLightingProxy.Protocol;

namespace RGB.NET.DynamicLightingProxy.Tests.Protocol;

[TestClass]
public sealed class LineReaderTest
{
    #region Methods

    private static async Task<List<string>> ReadAllAsync(string text, int chunkSize, int maxLength = 64)
    {
        using LineReader reader = new(new ChunkedStream(Encoding.UTF8.GetBytes(text), chunkSize), maxLength);

        List<string> lines = [];
        while (await reader.ReadLineAsync() is ReadOnlyMemory<byte> line)
            lines.Add(Encoding.UTF8.GetString(line.Span));

        return lines;
    }

    [TestMethod]
    public async Task LinesAreSplitWhereverTheReadsEnd()
    {
        const string TEXT = "first\nsecond line\r\nthird\n";
        foreach (int chunkSize in new[] { 1, 2, 3, 7, 100 })
            CollectionAssert.AreEqual(new[] { "first", "second line", "third" }, await ReadAllAsync(TEXT, chunkSize), $"chunks of {chunkSize}");
    }

    [TestMethod]
    public async Task EmptyLinesAreSkipped()
        => CollectionAssert.AreEqual(new[] { "a", "b" }, await ReadAllAsync("\n\r\na\n\n\r\nb\n\n", 3));

    [TestMethod]
    public async Task ALineTheStreamEndsInIsDropped()
        => CollectionAssert.AreEqual(new[] { "a" }, await ReadAllAsync("a\nunfinished", 4));

    [TestMethod]
    public async Task ALineOfTheMaximumLengthIsRead()
    {
        string line = new('x', 64);
        CollectionAssert.AreEqual(new[] { line, line }, await ReadAllAsync($"{line}\n{line}\r\n", 5));
    }

    [TestMethod]
    public async Task ALongerLineFails()
    {
        string line = new('x', 65);
        ProtocolException exception = await Assert.ThrowsExactlyAsync<ProtocolException>(() => ReadAllAsync($"{line}\n", 5));
        Assert.AreEqual(ErrorCodes.MESSAGE_TOO_LONG, exception.Code);

        // without its line break, it fails once there's no room left for it
        exception = await Assert.ThrowsExactlyAsync<ProtocolException>(() => ReadAllAsync(new string('x', 200), 5));
        Assert.AreEqual(ErrorCodes.MESSAGE_TOO_LONG, exception.Code);
    }

    [TestMethod]
    public async Task TheBufferGrowsForLongLines()
    {
        string line = new('x', 10_000);
        CollectionAssert.AreEqual(new[] { "a", line, "b" }, await ReadAllAsync($"a\n{line}\nb\n", 999, 20_000));
    }

    #endregion

    #region Types

    // returns at most a chunk per read, like a pipe that gets the data in pieces
    private sealed class ChunkedStream(byte[] data, int chunkSize) : Stream
    {
        private int _position;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            int count = Math.Min(Math.Min(chunkSize, buffer.Length), data.Length - _position);
            data.AsSpan(_position, count).CopyTo(buffer);
            _position += count;
            return count;
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => ValueTask.FromResult(Read(buffer.Span));

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    #endregion
}
